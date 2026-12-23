using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using FarolMl.Service.ServiceExtensions;
using Microsoft.Extensions.Logging;
using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.ExternalServices.MercadoLivre;

public sealed class MercadoLivreApiIntegrationService(
    IHttpClientFactory httpFactory,
    IConfiguration config,
    IMercadoLivreTokenService tokens,
    IFileRepository files,
    ILogger<MercadoLivreApiIntegrationService> log)
    : IMercadoLivreIntegrationService
{
    public bool IsLocal => false;

    private string _appToken = "";
    private DateTime _appTokenExpiresAt = DateTime.MinValue;
    private readonly SemaphoreSlim _appTokenGate = new(1, 1);

    private int MaxRetriesOnRateLimit => Math.Clamp(
        config.GetValue("MercadoLivre:MaxRetriesOnRateLimit", 3), 0, 5);

    private Task PaceAsync(CancellationToken ct)
    {
        var rps = Math.Clamp(config.GetValue(
            "MercadoLivre:MaxRequestsPerSecondPerCompany", 2.0), 0.1, 20.0);
        return Task.Delay(
            TimeSpan.FromMilliseconds(1000.0 / rps), ct);
    }

    private async Task<string> GetAppTokenAsync(CancellationToken ct)
    {
        if (_appToken.Length > 0 && DateTime.UtcNow < _appTokenExpiresAt)
            return _appToken;
        await _appTokenGate.WaitAsync(ct);
        try
        {
            if (_appToken.Length > 0 && DateTime.UtcNow < _appTokenExpiresAt)
                return _appToken;
            var token = await tokens.RequestTokenAsync(
                new Dictionary<string, string>
                {
                    ["grant_type"] = "client_credentials",
                    ["client_id"] = tokens.ClientId,
                    ["client_secret"] = tokens.ClientSecret,
                }, ct);
            _appToken = token.AccessToken;
            _appTokenExpiresAt = DateTime.UtcNow.AddSeconds(
                Math.Max(60, token.ExpiresIn - 300));
            return _appToken;
        }
        finally { _appTokenGate.Release(); }
    }

    private async Task<(int Status, string Body)> SendAsync(
        Func<string, HttpRequestMessage> build, string accessToken,
        CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            using var http = httpFactory.CreateClient("mercadolivre");
            using var request = build(accessToken);
            using var response = await http.SendAsync(request, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            if ((int)response.StatusCode != 429
                || attempt >= MaxRetriesOnRateLimit)
            {
                if ((int)response.StatusCode is < 200 or >= 300)
                    log.LogWarning(
                        "ML HTTP {Method} {Path} respondeu {Status}.",
                        request.Method.Method,
                        request.RequestUri?.AbsolutePath,
                        (int)response.StatusCode);
                return ((int)response.StatusCode, body);
            }
            var retryAfter = response.Headers.RetryAfter?.Delta
                ?? response.Headers.RetryAfter?.Date - DateTimeOffset.UtcNow;
            var backoff = TimeSpan.FromSeconds(Math.Pow(2, attempt));
            var wait = retryAfter is { } asked && asked > backoff
                ? asked : backoff;
            wait += TimeSpan.FromMilliseconds(Random.Shared.Next(0, 500));
            log.LogWarning(
                "ML 429 em {Method} {Path}; aguardando " +
                "{WaitSeconds:0.0}s antes da tentativa {Attempt} " +
                "de {MaxRetries}.",
                request.Method.Method,
                request.RequestUri?.AbsolutePath,
                wait.TotalSeconds, attempt + 2,
                MaxRetriesOnRateLimit + 1);
            await Task.Delay(wait, ct);
        }
    }

    private static HttpRequestMessage JsonRequest(
        HttpMethod method, string url, string accessToken,
        string jsonBody = "")
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);
        if (jsonBody.Length > 0)
            request.Content = new StringContent(
                jsonBody, Encoding.UTF8, "application/json");
        return request;
    }

    private async Task<(int Status, string Body)> SellerCallAsync(
        Guid companyId,
        Func<string, HttpRequestMessage> build, CancellationToken ct)
    {
        var token = await tokens.GetSellerTokenAsync(companyId, ct);
        var result = await SendAsync(build, token, ct);
        if (result.Status != 401) return result;
        tokens.Invalidate(companyId);
        token = await tokens.GetSellerTokenAsync(companyId, ct);
        return await SendAsync(build, token, ct);
    }

    private static JsonDocument ParseOk(
        (int Status, string Body) result, string what)
    {
        if (result.Status is < 200 or >= 300)
            throw new AppException(
                $"Mercado Livre recusou {what} ({result.Status})." +
                (result.Status == 403
                    ? " Pode ser permissão/escopo do aplicativo ou da loja."
                    : "") + ErrorDetail(result.Body));
        return JsonDocument.Parse(result.Body);
    }

    private static string ErrorDetail(string body)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            var parts = new List<string>();
            var message = Str(json.RootElement, "message");
            if (message.Length > 0) parts.Add(message);
            if (json.RootElement.TryGetProperty("cause", out var causes)
                && causes.ValueKind == JsonValueKind.Array)
                foreach (var cause in causes.EnumerateArray())
                {
                    var text = cause.ValueKind == JsonValueKind.Object
                        ? Str(cause, "message") : "";
                    if (text.Length > 0 && !parts.Contains(text))
                        parts.Add(text);
                    if (parts.Count >= 3) break;
                }
            var detail = string.Join(" ", parts);
            return detail.Length == 0 ? ""
                : " " + (detail.Length > 300 ? detail[..300] : detail);
        }
        catch (JsonException) { return ""; }
    }

    private static string Str(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v)
            && v.ValueKind == JsonValueKind.String
            ? v.GetString() ?? "" : "";

    private static decimal? Dec(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v)
            && v.ValueKind == JsonValueKind.Number
            ? v.GetDecimal() : null;

    private static int Int(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v)
            && v.ValueKind == JsonValueKind.Number
            ? v.GetInt32() : 0;

    public async Task<CatalogSheetSearchResultDto> SearchCatalogSheetsAsync(
        Guid companyId, string query, int offset, int limit,
        CancellationToken ct = default)
    {
        CatalogSheetSearchRules.ValidateAndTokenize(query);
        var (pageOffset, pageLimit) =
            CatalogSheetSearchRules.Page(offset, limit);
        var url = tokens.ApiBaseUrl +
            "/products/search?site_id=MLB" +
            $"&offset={pageOffset}&limit={pageLimit}&q=" +
            Uri.EscapeDataString(query ?? "");
        var appToken = await GetAppTokenAsync(ct);
        var result = await SendAsync(
            token => JsonRequest(HttpMethod.Get, url, token), appToken, ct);
        using var json = ParseOk(result, "a busca no catálogo");
        var sheets = new List<CatalogSheetDto>();
        if (json.RootElement.TryGetProperty("results", out var results))
            foreach (var item in results.EnumerateArray())
                sheets.Add(new CatalogSheetDto(
                    Str(item, "id"), Str(item, "name"), null, "novo", "", "",
                    Str(item, "domain_id"), true));
        var total = pageOffset + sheets.Count;
        if (json.RootElement.TryGetProperty("paging", out var paging)
            && paging.TryGetProperty("total", out var pagingTotal)
            && pagingTotal.ValueKind == JsonValueKind.Number)
            total = pagingTotal.GetInt32();
        return new CatalogSheetSearchResultDto(
            sheets, total, pageOffset, pageLimit);
    }

    public async Task<CompetitionDto> GetCompetitionAsync(
        SyncAdRow ad, CancellationToken ct = default)
    {
        if (ad.MlId.Length == 0)
            throw new AppException(
                "Anúncio sem código do Mercado Livre para consultar a disputa.");
        var url = $"{tokens.ApiBaseUrl}/items/{ad.MlId}/price_to_win?version=v2";
        var result = await SellerCallAsync(
            ad.CompanyId,
            token => JsonRequest(HttpMethod.Get, url, token), ct);
        using var json = ParseOk(result, "a consulta de price_to_win");
        var root = json.RootElement;
        var boosts = new List<string>();
        if (root.TryGetProperty("boosts", out var boostList)
            && boostList.ValueKind == JsonValueKind.Array)
            foreach (var boost in boostList.EnumerateArray())
                boosts.Add(Str(boost, "id"));
        return new CompetitionDto(
            ad.Id, ad.CatalogProductId,
            Str(root, "status") is { Length: > 0 } status ? status : "listed",
            Dec(root, "price_to_win"), ad.Price,
            root.TryGetProperty("visit_share", out var share)
                && share.ValueKind == JsonValueKind.Number
                ? share.GetDouble() : 0,
            Int(root, "competitors_sharing_first_place"),
            boosts, "", null, DateTime.UtcNow);
    }

    public async Task<(int Visits, int SalesCount)> GetAdMetricsAsync(
        SyncAdRow ad, CancellationToken ct = default)
    {

        var item = await GetItemAsync(ad.CompanyId, ad.MlId, ct);
        await PaceAsync(ct);
        var sales = item?.SoldQuantity ?? ad.SalesCount;
        var visits = ad.Visits;
        try
        {
            var url = $"{tokens.ApiBaseUrl}/items/{ad.MlId}/visits";
            var result = await SellerCallAsync(
                ad.CompanyId,
                token => JsonRequest(HttpMethod.Get, url, token), ct);
            if (result.Status is >= 200 and < 300)
            {
                using var json = JsonDocument.Parse(result.Body);
                visits = Int(json.RootElement, "total_visits");
                if (visits == 0)
                    visits = Int(json.RootElement, "visits");
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex,
                "Visitas do anúncio {MlId} não coletadas nesta sincronização.",
                ad.MlId);
        }
        return (visits, sales);
    }

    public async Task<IReadOnlyList<QuestionRow>> FetchQuestionsAsync(
        Guid companyId, IReadOnlyList<SyncAdRow> ads,
        CancellationToken ct = default)
    {

        var adByMlId = ads
            .Where(a => a.MlId.Length > 0)
            .GroupBy(a => a.MlId)
            .ToDictionary(g => g.Key, g => g.First());
        var byQuestionId = new Dictionary<string, QuestionRow>();
        var firstStatus = true;
        foreach (var status in new[] { "UNANSWERED", "ANSWERED" })
        {
            if (!firstStatus) await PaceAsync(ct);
            firstStatus = false;
            var url = tokens.ApiBaseUrl +
                "/my/received_questions/search?status=" + status +
                "&sort_fields=date_created&sort_types=DESC&limit=50";
            var result = await SellerCallAsync(
                companyId,
                token => JsonRequest(HttpMethod.Get, url, token), ct);
            if (status == "ANSWERED"
                && result.Status is < 200 or >= 300)
            {
                log.LogWarning(
                    "Sync: perguntas respondidas não reconciliadas " +
                    "nesta rodada ({Status}); pendentes seguem.",
                    result.Status);
                continue;
            }
            using var json = ParseOk(result, "a listagem de perguntas");
            if (!json.RootElement.TryGetProperty(
                    "questions", out var questions))
                continue;
            foreach (var question in questions.EnumerateArray())
            {
                var snapshot = ParseQuestion(question);
                if (snapshot is null
                    || !adByMlId.TryGetValue(snapshot.MlItemId, out var ad))
                    continue;
                if (byQuestionId.TryGetValue(
                        snapshot.MlQuestionId, out var existing)
                    && existing.Status == "answered"
                    && snapshot.Status != "answered")
                    continue;
                byQuestionId[snapshot.MlQuestionId] = new QuestionRow(
                    Guid.Empty, companyId, ad.Id, ad.Title, null,
                    snapshot.MlQuestionId, snapshot.BuyerUsername,
                    snapshot.QuestionText, snapshot.Status,
                    snapshot.CreatedAt, DateTime.UtcNow,
                    snapshot.AnswerText,
                    snapshot.AnswerText.Length > 0
                        ? "Mercado Livre" : "",
                    snapshot.AnswerText.Length > 0
                        ? "mercado_livre" : "",
                    snapshot.AnsweredAt);
            }
        }
        return byQuestionId.Values.ToList();
    }

    private static MlQuestionSnapshot? ParseQuestion(JsonElement el)
    {
        var id = el.TryGetProperty("id", out var idValue)
            ? idValue.ValueKind == JsonValueKind.Number
                ? idValue.GetInt64().ToString()
                : idValue.GetString() ?? ""
            : "";
        if (id.Length == 0) return null;
        var buyer = "";
        if (el.TryGetProperty("from", out var from))
            buyer = Str(from, "nickname");
        if (buyer.Length == 0
            && el.TryGetProperty("from", out var fromId)
            && fromId.TryGetProperty("id", out var buyerId))
            buyer = buyerId.ToString();
        var created = DateTime.UtcNow;
        if (DateTime.TryParse(Str(el, "date_created"), out var parsed))
            created = parsed.ToUniversalTime();
        var answerText = "";
        DateTime? answeredAt = null;
        if (el.TryGetProperty("answer", out var answer)
            && answer.ValueKind == JsonValueKind.Object)
        {
            answerText = Str(answer, "text");
            if (DateTime.TryParse(
                    Str(answer, "date_created"), out var answerDate))
                answeredAt = answerDate.ToUniversalTime();
        }
        var status = Str(el, "status") == "ANSWERED"
                     || answerText.Length > 0
            ? "answered" : "pending";
        return new MlQuestionSnapshot(
            id, Str(el, "item_id"), buyer, Str(el, "text"),
            status, created, answerText, answeredAt);
    }

    public async Task<MlQuestionSnapshot?> GetQuestionAsync(
        Guid companyId, string mlQuestionId, CancellationToken ct = default)
    {
        var url = $"{tokens.ApiBaseUrl}/questions/{mlQuestionId}";
        var result = await SellerCallAsync(
            companyId,
            token => JsonRequest(HttpMethod.Get, url, token), ct);
        if (result.Status is 404 or 410) return null;
        using var json = ParseOk(result, "a consulta da pergunta");
        return ParseQuestion(json.RootElement);
    }

    public async Task AnswerQuestionAsync(
        Guid companyId, string mlQuestionId, string answerText,
        CancellationToken ct = default)
    {
        try
        {
            var current = await GetQuestionAsync(
                companyId, mlQuestionId, ct);
            if (current is { Status: "answered" }) return;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex,
                "Pergunta {MlQuestionId} não relida antes da " +
                "resposta; tentando enviar mesmo assim.",
                mlQuestionId);
        }
        var payload = JsonSerializer.Serialize(new
        {
            question_id = long.TryParse(mlQuestionId, out var numericId)
                ? (object)numericId : mlQuestionId,
            text = answerText,
        });
        var url = tokens.ApiBaseUrl + "/answers";
        var result = await SellerCallAsync(
            companyId,
            token => JsonRequest(HttpMethod.Post, url, token, payload),
            ct);
        if (result.Status is >= 200 and < 300)
        {
            log.LogInformation(
                "Resposta da pergunta {MlQuestionId} aceita pelo " +
                "Mercado Livre ({Status}).",
                mlQuestionId, result.Status);
            return;
        }
        try
        {
            var after = await GetQuestionAsync(
                companyId, mlQuestionId, ct);
            if (after is { Status: "answered" })
            {
                log.LogWarning(
                    "Resposta da pergunta {MlQuestionId} recusada " +
                    "({Status}), mas a pergunta já consta respondida " +
                    "no Mercado Livre; reconciliando localmente.",
                    mlQuestionId, result.Status);
                return;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex,
                "Pergunta {MlQuestionId} não relida após recusa " +
                "da resposta ({Status}).",
                mlQuestionId, result.Status);
        }
        throw new AppException(
            $"Mercado Livre recusou o envio da resposta " +
            $"({result.Status})." +
            (result.Status == 403
                ? " Pode ser permissão/escopo do aplicativo ou da loja."
                : "") + ErrorDetail(result.Body));
    }

    public async Task<decimal?> GetPriceSuggestionAsync(
        SyncAdRow ad, CancellationToken ct = default)
    {
        if (ad.MlId.Length == 0) return null;
        var url = $"{tokens.ApiBaseUrl}/suggestions/items/{ad.MlId}/details";
        var result = await SellerCallAsync(
            ad.CompanyId,
            token => JsonRequest(HttpMethod.Get, url, token), ct);

        if (result.Status is 404 or 403 or 410) return null;
        using var json = ParseOk(result, "a sugestão de preço");
        return Dec(json.RootElement, "suggested_price")
            ?? Dec(json.RootElement, "price");
    }

    public async Task<PublishResult> PublishAdAsync(
        AdDto ad, CancellationToken ct = default)
    {
        using var partScope = LogPart.Scope(log, LogPart.Publish);
        log.LogInformation(
            "Publish: anúncio {AdId} empresa {CompanyId} " +
            "ml_id={MlId} preço {Price} estoque {Stock}.",
            ad.Id, ad.CompanyId,
            ad.MlId.Length > 0 ? ad.MlId : "(novo)",
            ad.Price, ad.Stock);
        if (ad.Title.Trim().Length == 0 || ad.Price is null or <= 0
            || ad.Stock is null or < 1)
            throw new AppException(
                "Título, preço maior que zero e estoque de pelo menos 1 " +
                "são obrigatórios para publicar no Mercado Livre.");
        var description = ad.Notes.Length > 0 ? ad.Notes : ad.Title;
        var pictures = await PictureSourcesAsync(ad, ct)
            ?? await CatalogPictureSourcesAsync(ad, ct)
            ?? throw new AppException(
                "Foto do produto é obrigatória para publicar no " +
                "Mercado Livre. Adicione uma foto e tente de novo.");
        if (ad.MlId.Length == 0)
        {
            var (categoryId, attributes, catalogName) =
                await CategoryAndAttributesAsync(ad, ct);
            var familyName = FamilyName(ad, catalogName);
            var useFamilyName =
                await IsUserProductSellerAsync(ad.CompanyId, ct);
            string Payload(bool family) => JsonSerializer.Serialize(
                new Dictionary<string, object?>
                {
                    [family ? "family_name" : "title"] =
                        family ? familyName : ad.Title,
                    ["category_id"] = categoryId,
                    ["price"] = ad.Price.Value,
                    ["currency_id"] = "BRL",
                    ["available_quantity"] = ad.Stock.Value,
                    ["buying_mode"] = "buy_it_now",
                    ["condition"] = ad.Condition == "usado"
                        ? "used" : "new",
                    ["listing_type_id"] =
                        config["MercadoLivre:ListingTypeId"]
                        ?? "gold_special",
                    ["seller_custom_field"] = ad.Sku.Length > 0
                        ? ad.Sku : null,
                    ["catalog_product_id"] = ad.CatalogListing
                        && ad.CatalogProductId.Length > 0
                        ? ad.CatalogProductId : null,
                    ["attributes"] = attributes,
                    ["pictures"] = pictures,
                });
            var result = await SellerCallAsync(
                ad.CompanyId,
                token => JsonRequest(
                    HttpMethod.Post, tokens.ApiBaseUrl + "/items",
                    token, Payload(useFamilyName)), ct);
            if (!useFamilyName && result.Status == 400
                && result.Body.Contains(
                    "family_name", StringComparison.OrdinalIgnoreCase))
            {
                log.LogWarning(
                    "Publish: Mercado Livre exigiu family_name para " +
                    "o anúncio {AdId}; republicando como família " +
                    "{FamilyName} sem title.", ad.Id, familyName);
                result = await SellerCallAsync(
                    ad.CompanyId,
                    token => JsonRequest(
                        HttpMethod.Post, tokens.ApiBaseUrl + "/items",
                        token, Payload(true)), ct);
            }
            using var json = ParseOk(result, "a publicação do anúncio");
            var mlId = Str(json.RootElement, "id");
            if (mlId.Length == 0)
                throw new AppException(
                    "Mercado Livre aceitou a publicação sem devolver " +
                    "o código do anúncio.");
            await CapturePictureUrlAsync(ad, mlId, ct);
            await SendDescriptionAsync(ad.CompanyId, mlId, description, ct);
            log.LogInformation(
                "Publish: anúncio {AdId} publicado como {MlId}.",
                ad.Id, mlId);
            return new PublishResult(true, mlId,
                "Mercado Livre: anúncio publicado pela API.");
        }
        var updateFields = new Dictionary<string, object?>
        {
            ["price"] = ad.Price.Value,
            ["available_quantity"] = ad.Stock.Value,
            ["status"] = "active",
            ["pictures"] = pictures,
        };
        if (!await IsUserProductSellerAsync(ad.CompanyId, ct))
            updateFields["title"] = ad.Title;
        var update = JsonSerializer.Serialize(updateFields);
        var updated = await SellerCallAsync(
            ad.CompanyId,
            token => JsonRequest(
                HttpMethod.Put, $"{tokens.ApiBaseUrl}/items/{ad.MlId}",
                token, update), ct);
        using var updateJson = ParseOk(updated, "a atualização do anúncio");
        await CapturePictureUrlAsync(ad, ad.MlId, ct);
        await SendDescriptionAsync(ad.CompanyId, ad.MlId, description, ct);
        return new PublishResult(true, ad.MlId,
            "Mercado Livre: anúncio atualizado pela API.");
    }

    private async Task<bool> IsUserProductSellerAsync(
        Guid companyId, CancellationToken ct)
    {
        var me = await SellerCallAsync(
            companyId,
            token => JsonRequest(
                HttpMethod.Get, tokens.ApiBaseUrl + "/users/me", token),
            ct);
        if (me.Status is < 200 or >= 300) return false;
        using var json = JsonDocument.Parse(me.Body);
        return json.RootElement.TryGetProperty("tags", out var tags)
            && tags.ValueKind == JsonValueKind.Array
            && tags.EnumerateArray().Any(tag =>
                tag.ValueKind == JsonValueKind.String
                && tag.GetString() == "user_product_seller");
    }

    private static string FamilyName(AdDto ad, string catalogName)
    {
        var name = catalogName.Trim().Length > 0
            ? catalogName.Trim() : ad.Title.Trim();
        if (name.Length <= 60) return name;
        var cut = name[..60];
        var space = cut.LastIndexOf(' ');
        return (space > 0 ? cut[..space] : cut).TrimEnd();
    }

    private async Task<(
        string CategoryId, List<object> Attributes, string CatalogName)>
        CategoryAndAttributesAsync(AdDto ad, CancellationToken ct)
    {
        var categoryId = "";
        var catalogName = "";
        var attributes = new List<Dictionary<string, object?>>();
        if (ad.CatalogListing && ad.CatalogProductId.Length > 0)
        {
            var product = await SellerCallAsync(
                ad.CompanyId,
                token => JsonRequest(
                    HttpMethod.Get,
                    $"{tokens.ApiBaseUrl}/products/" +
                    Uri.EscapeDataString(ad.CatalogProductId), token), ct);
            if (product.Status is >= 200 and < 300)
            {
                using var json = JsonDocument.Parse(product.Body);
                categoryId = Str(json.RootElement, "category_id");
                catalogName = Str(json.RootElement, "name");
                if (catalogName.Length == 0)
                    catalogName = Str(json.RootElement, "title");
                AddAttributes(attributes, json.RootElement);
            }
        }
        if (categoryId.Length == 0)
        {
            var url = tokens.ApiBaseUrl +
                "/sites/MLB/domain_discovery/search?q=" +
                Uri.EscapeDataString(ad.Title);
            var predicted = await SellerCallAsync(
                ad.CompanyId,
                token => JsonRequest(HttpMethod.Get, url, token), ct);
            if (predicted.Status is >= 200 and < 300)
            {
                using var json = JsonDocument.Parse(predicted.Body);
                if (json.RootElement.ValueKind == JsonValueKind.Array
                    && json.RootElement.GetArrayLength() > 0)
                {
                    var first = json.RootElement[0];
                    categoryId = Str(first, "category_id");
                    AddAttributes(attributes, first);
                }
            }
        }
        if (categoryId.Length == 0)
            categoryId = config["MercadoLivre:DefaultCategoryId"]
                ?? throw new AppException(
                    "Não foi possível identificar a categoria do produto " +
                    "no Mercado Livre. Revise o título ou vincule uma " +
                    "ficha de catálogo e tente de novo.");
        await AddRequiredAttributesAsync(ad, categoryId, attributes, ct);
        return (categoryId,
            attributes.Cast<object>().ToList(), catalogName);
    }

    private static void AddAttributes(
        List<Dictionary<string, object?>> attributes, JsonElement owner)
    {
        if (!owner.TryGetProperty("attributes", out var list)
            || list.ValueKind != JsonValueKind.Array) return;
        foreach (var attribute in list.EnumerateArray())
        {
            var id = Str(attribute, "id");
            if (id.Length == 0
                || attributes.Any(a => Equals(a["id"], id))) continue;
            var valueId = Str(attribute, "value_id");
            var valueName = Str(attribute, "value_name");
            if (valueId.Length == 0 && valueName.Length == 0) continue;
            attributes.Add(new Dictionary<string, object?>
            {
                ["id"] = id,
                ["value_id"] = valueId.Length > 0 ? valueId : null,
                ["value_name"] = valueName.Length > 0 ? valueName : null,
            });
        }
    }

    private async Task AddRequiredAttributesAsync(
        AdDto ad, string categoryId,
        List<Dictionary<string, object?>> attributes,
        CancellationToken ct)
    {
        var result = await SellerCallAsync(
            ad.CompanyId,
            token => JsonRequest(
                HttpMethod.Get,
                $"{tokens.ApiBaseUrl}/categories/{categoryId}/attributes",
                token), ct);
        if (result.Status is < 200 or >= 300) return;
        using var json = JsonDocument.Parse(result.Body);
        if (json.RootElement.ValueKind != JsonValueKind.Array) return;
        foreach (var attribute in json.RootElement.EnumerateArray())
        {
            var id = Str(attribute, "id");
            if (id.Length == 0
                || attributes.Any(a => Equals(a["id"], id))) continue;
            var required = attribute.TryGetProperty("tags", out var tags)
                && tags.ValueKind == JsonValueKind.Object
                && ((tags.TryGetProperty("required", out var flag)
                        && flag.ValueKind == JsonValueKind.True)
                    || (tags.TryGetProperty(
                            "catalog_required", out var catalogFlag)
                        && catalogFlag.ValueKind == JsonValueKind.True));
            var known = KnownAttributeValue(ad, id);
            if (!required && known.Length == 0) continue;
            var valueName = known.Length > 0
                ? known : FallbackAttributeValue(ad, attribute);
            if (valueName.Length == 0) continue;
            var valueId = MatchingValueId(attribute, valueName);
            attributes.Add(new Dictionary<string, object?>
            {
                ["id"] = id,
                ["value_id"] = valueId.Length > 0 ? valueId : null,
                ["value_name"] = valueId.Length > 0 ? null : valueName,
            });
        }
    }

    private static string KnownAttributeValue(AdDto ad, string id) =>
        id switch
        {
            "GTIN" or "EAN" => ad.Barcode,
            "SELLER_SKU" => ad.Sku,
            "PART_NUMBER" => ad.PartNumber,
            "OEM_CODE" or "OEM_PART_NUMBER" => ad.OemCode,
            "BRAND" => ad.Title.Split(' ',
                StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault() ?? "",
            "MODEL" => ad.Title.Length > 60
                ? ad.Title[..60] : ad.Title,
            _ => "",
        };

    private static string FallbackAttributeValue(
        AdDto ad, JsonElement attribute)
    {
        var valueType = Str(attribute, "value_type");
        if (valueType == "boolean") return "Não";
        if (attribute.TryGetProperty("values", out var values)
            && values.ValueKind == JsonValueKind.Array
            && values.GetArrayLength() > 0)
            return Str(values[0], "name");
        return valueType is "number" or "number_unit"
            ? "1" : "Não informado";
    }

    private static string MatchingValueId(
        JsonElement attribute, string valueName)
    {
        if (!attribute.TryGetProperty("values", out var values)
            || values.ValueKind != JsonValueKind.Array) return "";
        foreach (var value in values.EnumerateArray())
            if (string.Equals(Str(value, "name"), valueName,
                    StringComparison.OrdinalIgnoreCase))
                return Str(value, "id");
        return "";
    }

    private async Task<object?> PictureSourcesAsync(
        AdDto ad, CancellationToken ct)
    {
        if (ad.PhotoKey is not { } key || key == Guid.Empty) return null;
        var file = await files.GetAsync(key, ct);
        if (file is null) return null;
        if (file.ExternalUrl.Length > 0)
            return new[] { new { source = file.ExternalUrl } };
        if (file.ContentBase64.Length == 0) return null;
        byte[] bytes;
        try { bytes = Convert.FromBase64String(file.ContentBase64); }
        catch (FormatException)
        {
            throw new AppException(
                "A foto do anúncio está inválida. Envie a foto de novo.");
        }
        var extension = file.MimeType switch
        {
            "image/png" => "png",
            "image/webp" => "webp",
            _ => "jpg",
        };
        var result = await SellerCallAsync(
            ad.CompanyId,
            token =>
            {
                var request = new HttpRequestMessage(
                    HttpMethod.Post,
                    tokens.ApiBaseUrl + "/pictures/items/upload");
                request.Headers.Authorization =
                    new AuthenticationHeaderValue("Bearer", token);
                var form = new MultipartFormDataContent();
                var content = new ByteArrayContent(bytes);
                content.Headers.ContentType =
                    new MediaTypeHeaderValue(
                        file.MimeType.Length > 0
                            ? file.MimeType : "image/jpeg");
                form.Add(content, "file", $"photo.{extension}");
                request.Content = form;
                return request;
            }, ct);
        using var json = ParseOk(result, "o envio da foto do anúncio");
        var pictureId = Str(json.RootElement, "id");
        if (pictureId.Length == 0)
            throw new AppException(
                "Mercado Livre não devolveu o código da foto enviada.");
        return new[] { new { id = pictureId } };
    }

    private async Task<object?> CatalogPictureSourcesAsync(
        AdDto ad, CancellationToken ct)
    {
        if (!ad.CatalogListing || ad.CatalogProductId.Length == 0)
            return null;
        var result = await SellerCallAsync(
            ad.CompanyId,
            token => JsonRequest(
                HttpMethod.Get,
                $"{tokens.ApiBaseUrl}/products/" +
                Uri.EscapeDataString(ad.CatalogProductId), token), ct);
        if (result.Status is < 200 or >= 300) return null;
        using var json = JsonDocument.Parse(result.Body);
        if (!json.RootElement.TryGetProperty("pictures", out var pictures)
            || pictures.ValueKind != JsonValueKind.Array)
            return null;
        foreach (var picture in pictures.EnumerateArray())
        {
            var url = Str(picture, "secure_url");
            if (url.Length == 0) url = Str(picture, "url");
            if (url.Length > 0)
                return new[] { new { source = url } };
        }
        return null;
    }

    private async Task CapturePictureUrlAsync(
        AdDto ad, string mlId, CancellationToken ct)
    {
        if (ad.PhotoKey is not { } key || key == Guid.Empty
            || mlId.Length == 0) return;
        try
        {
            var file = await files.GetAsync(key, ct);
            if (file is null || file.ContentBase64.Length == 0) return;
            var result = await SellerCallAsync(
                ad.CompanyId,
                token => JsonRequest(
                    HttpMethod.Get,
                    $"{tokens.ApiBaseUrl}/items/{mlId}?attributes=pictures",
                    token), ct);
            using var json = ParseOk(result, "a leitura das fotos");
            if (!json.RootElement.TryGetProperty("pictures", out var pictures)
                || pictures.ValueKind != JsonValueKind.Array
                || pictures.GetArrayLength() == 0) return;
            var first = pictures[0];
            var url = Str(first, "secure_url");
            if (url.Length == 0) url = Str(first, "url");
            if (url.Length == 0) return;
            await files.SetExternalUrlAsync(key, url, ct);
            log.LogInformation(
                "Foto do anúncio {MlId} agora vem do Mercado Livre; "
                + "base64 descartado do banco.", mlId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex,
                "Foto do anúncio {MlId} publicada, mas a URL do "
                + "Mercado Livre não foi capturada; base64 mantido.",
                mlId);
        }
    }

    private async Task SendDescriptionAsync(
        Guid companyId, string mlId, string description,
        CancellationToken ct)
    {

        if (mlId.Length == 0 || description.Length == 0) return;
        var payload = JsonSerializer.Serialize(new { plain_text = description });
        try
        {
            var result = await SellerCallAsync(
                companyId,
                token => JsonRequest(
                    HttpMethod.Put,
                    $"{tokens.ApiBaseUrl}/items/{mlId}/description",
                    token, payload), ct);
            if (result.Status is < 200 or >= 300)
                log.LogWarning(
                    "Descrição do anúncio {MlId} recusada ({Status}).",
                    mlId, result.Status);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex,
                "Descrição do anúncio {MlId} não enviada.", mlId);
        }
    }

    public async Task<PublishResult> PauseAdAsync(
        Guid companyId, string mlId, CancellationToken ct = default)
    {
        var payload = JsonSerializer.Serialize(new { status = "paused" });
        var result = await SellerCallAsync(
            companyId,
            token => JsonRequest(
                HttpMethod.Put, $"{tokens.ApiBaseUrl}/items/{mlId}",
                token, payload), ct);
        using var json = ParseOk(result, "a pausa do anúncio");
        return new PublishResult(true, mlId,
            "Mercado Livre: anúncio pausado.");
    }

    public Task<(decimal, int)> ComparePriceAsync(
        Guid adId, decimal currentPrice, decimal? savedMarketPrice,
        CancellationToken ct = default) =>
        Task.FromResult((savedMarketPrice ?? currentPrice, 0));

    public async Task<IReadOnlyList<string>> ListSellerItemIdsAsync(
        Guid companyId, CancellationToken ct = default)
    {

        var me = await SellerCallAsync(
            companyId,
            token => JsonRequest(
                HttpMethod.Get, tokens.ApiBaseUrl + "/users/me", token), ct);
        using var meJson = ParseOk(me, "a identificação da loja");
        var sellerId = meJson.RootElement.TryGetProperty("id", out var id)
            ? id.GetInt64() : 0;
        var ids = new List<string>();
        var scrollId = "";
        var useOffset = false;

        for (var page = 0; page < 1000; page++)
        {
            var url = $"{tokens.ApiBaseUrl}/users/{sellerId}/items/search" +
                (useOffset
                    ? $"?limit=100&offset={ids.Count}"
                    : "?search_type=scan&limit=100" +
                      (scrollId.Length > 0
                          ? "&scroll_id=" + Uri.EscapeDataString(scrollId)
                          : ""));
            var result = await SellerCallAsync(
                companyId,
                token => JsonRequest(HttpMethod.Get, url, token), ct);
            if (!useOffset && result.Status is 404 or 410)
            {
                log.LogWarning(
                    "Sync: listagem scan de anúncios respondeu " +
                    "{Status}; usando paginação por offset.",
                    result.Status);
                useOffset = true;
                ids.Clear();
                scrollId = "";
                await PaceAsync(ct);
                continue;
            }
            using var json = ParseOk(result, "a listagem de anúncios da loja");
            var root = json.RootElement;
            var pageIds = new List<string>();
            if (root.TryGetProperty("results", out var results))
                foreach (var item in results.EnumerateArray())
                    if (item.ValueKind == JsonValueKind.String
                        && item.GetString() is { Length: > 0 } itemId)
                        pageIds.Add(itemId);
            ids.AddRange(pageIds);
            scrollId = Str(root, "scroll_id");
            if (pageIds.Count == 0
                || (!useOffset && scrollId.Length == 0)
                || (useOffset && pageIds.Count < 100))
                break;
            await PaceAsync(ct);
        }
        return ids.Distinct().ToList();
    }

    public async Task<IReadOnlyList<MlItemSnapshot>> GetItemsAsync(
        Guid companyId, IReadOnlyList<string> mlIds,
        CancellationToken ct = default)
    {

        var snapshots = new List<MlItemSnapshot>();
        var firstBatch = true;
        foreach (var batch in mlIds.Chunk(20))
        {
            if (!firstBatch) await PaceAsync(ct);
            firstBatch = false;
            var url = tokens.ApiBaseUrl + "/items/bulk?ids=" +
                string.Join(",", batch.Select(Uri.EscapeDataString));
            var result = await SellerCallAsync(
                companyId,
                token => JsonRequest(HttpMethod.Get, url, token), ct);
            if (result.Status is 404 or 410)
            {
                log.LogWarning(
                    "Sync: leitura em lote de anúncios respondeu " +
                    "{Status}; lendo anúncio por anúncio.",
                    result.Status);
                var firstItem = true;
                foreach (var mlId in batch)
                {
                    if (!firstItem) await PaceAsync(ct);
                    firstItem = false;
                    var snapshot = await GetItemAsync(companyId, mlId, ct);
                    if (snapshot is not null)
                        snapshots.Add(snapshot);
                }
                continue;
            }
            using var json = ParseOk(result, "a leitura dos anúncios");
            if (json.RootElement.ValueKind != JsonValueKind.Array)
                continue;
            foreach (var entry in json.RootElement.EnumerateArray())
            {
                var code = Int(entry, "code");
                if (code == 0) code = Int(entry, "status_code");
                if (code is not (0 or 200)) continue;
                if (entry.TryGetProperty("body", out var body)
                    && ParseItem(body) is { } snapshot)
                    snapshots.Add(snapshot);
            }
        }
        return snapshots;
    }

    public async Task<MlItemSnapshot?> GetItemAsync(
        Guid companyId, string mlId, CancellationToken ct = default)
    {
        if (mlId.Length == 0) return null;
        var url = $"{tokens.ApiBaseUrl}/items/{mlId}";
        var result = await SellerCallAsync(
            companyId,
            token => JsonRequest(HttpMethod.Get, url, token), ct);
        if (result.Status is 404 or 410) return null;
        using var json = ParseOk(result, "a leitura do anúncio");
        return ParseItem(json.RootElement);
    }

    public async Task<IReadOnlyList<PostSaleOrderSnapshot>>
        GetRecentOrdersForPostSaleAsync(
            Guid companyId, long mlUserId,
            CancellationToken ct = default)
    {
        var from = DateTime.UtcNow.AddDays(-60)
            .ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        var url = tokens.ApiBaseUrl + "/orders/search" +
            $"?seller={mlUserId}&order.status=paid" +
            "&order.date_closed.from=" + Uri.EscapeDataString(from) +
            "&sort=date_desc&limit=50&offset=0";
        var result = await SellerCallAsync(
            companyId,
            token => JsonRequest(HttpMethod.Get, url, token), ct);
        using var json = ParseOk(
            result, "a listagem de pedidos do pós-venda");
        var orders = new List<PostSaleOrderSnapshot>();
        if (!json.RootElement.TryGetProperty("results", out var results)
            || results.ValueKind != JsonValueKind.Array)
            return orders;
        foreach (var order in results.EnumerateArray())
        {
            var orderId = IdText(order, "id");
            if (orderId.Length == 0) continue;
            var packId = PostSaleMessageRules.PackIdOrOrderId(
                IdText(order, "pack_id"), orderId);
            var buyer = order.TryGetProperty("buyer", out var buyerEl)
                ? buyerEl : default;
            var shipping = order.TryGetProperty("shipping", out var ship)
                ? ship : default;
            var title = "";
            var mlItemId = "";
            if (order.TryGetProperty("order_items", out var orderItems)
                && orderItems.ValueKind == JsonValueKind.Array)
                foreach (var orderItem in orderItems.EnumerateArray())
                {
                    if (!orderItem.TryGetProperty("item", out var item))
                        continue;
                    title = Str(item, "title");
                    mlItemId = Str(item, "id");
                    break;
                }
            DateTime? dateClosed = null;
            if (DateTime.TryParse(Str(order, "date_closed"), out var closed))
                dateClosed = closed.ToUniversalTime();
            orders.Add(new PostSaleOrderSnapshot(
                orderId, packId,
                buyer.ValueKind == JsonValueKind.Object
                    ? Long(buyer, "id") : 0,
                buyer.ValueKind == JsonValueKind.Object
                    ? Str(buyer, "nickname") : "",
                title, mlItemId, Str(order, "status"),
                shipping.ValueKind == JsonValueKind.Object
                    ? Str(shipping, "status") : "",
                shipping.ValueKind == JsonValueKind.Object
                    ? Str(shipping, "substatus") : "",
                dateClosed));
        }
        return orders;
    }

    public async Task<IReadOnlyList<PostSaleUnreadSnapshot>>
        GetUnreadPostSaleAsync(
            Guid companyId, long sellerId,
            CancellationToken ct = default)
    {
        var url = tokens.ApiBaseUrl +
            "/messages/unread?tag=post_sale&role=seller";
        var result = await SellerCallAsync(
            companyId,
            token => JsonRequest(HttpMethod.Get, url, token), ct);
        if (result.Status is 404 or 410) return [];
        using var json = ParseOk(
            result, "a consulta de mensagens não lidas do pós-venda");
        return ParseUnreadPostSale(json.RootElement, sellerId);
    }

    public async Task<IReadOnlyList<PostSaleMessageSnapshot>>
        GetPostSaleMessagesAsync(
            Guid companyId, string packId, long sellerId,
            CancellationToken ct = default)
    {
        var url = tokens.ApiBaseUrl +
            $"/messages/packs/{Uri.EscapeDataString(packId)}" +
            $"/sellers/{sellerId}?tag=post_sale&limit=50&offset=0";
        var result = await SellerCallAsync(
            companyId,
            token => JsonRequest(HttpMethod.Get, url, token), ct);
        if (result.Status is 404 or 410) return [];
        using var json = ParseOk(
            result, "a leitura da conversa pós-venda");
        return ParsePostSaleMessages(json.RootElement);
    }

    public async Task<PostSaleMessageSnapshot?> GetPostSaleMessageAsync(
        Guid companyId, string mlMessageId,
        CancellationToken ct = default)
    {
        var url = tokens.ApiBaseUrl +
            $"/messages/{Uri.EscapeDataString(mlMessageId)}?tag=post_sale";
        var result = await SellerCallAsync(
            companyId,
            token => JsonRequest(HttpMethod.Get, url, token), ct);
        if (result.Status is 404 or 410) return null;
        using var json = ParseOk(
            result, "a leitura da mensagem pós-venda");
        return ParsePostSaleMessage(json.RootElement);
    }

    public async Task<PostSaleMessageSnapshot> SendPostSaleMessageAsync(
        Guid companyId, string packId, long sellerId,
        long recipientUserId, string text,
        CancellationToken ct = default)
    {
        if (packId.Trim().Length == 0 || sellerId == 0
            || recipientUserId == 0)
            throw new AppException(
                "Conversa pós-venda sem pedido, vendedor ou " +
                "destinatário identificado no Mercado Livre; " +
                "atualize a conversa antes de enviar.");
        var clean = PostSaleMessageRules.ValidateText(text);
        var payload = JsonSerializer.Serialize(new
        {
            from = new { user_id = sellerId },
            to = new { user_id = recipientUserId },
            text = clean,
        });
        var url = tokens.ApiBaseUrl +
            $"/messages/packs/{Uri.EscapeDataString(packId.Trim())}" +
            $"/sellers/{sellerId}?tag=post_sale";
        var result = await SellerCallAsync(
            companyId,
            token => JsonRequest(HttpMethod.Post, url, token, payload),
            ct);
        if (result.Status is < 200 or >= 300)
            throw new AppException(
                $"Mercado Livre recusou o envio da mensagem " +
                $"pós-venda ({result.Status})." +
                (result.Status == 403
                    ? " Pode ser permissão de Comunicações (escrita) " +
                      "do aplicativo ou da loja: reconecte a loja " +
                      "autorizando Comunicações e tente de novo."
                    : result.Status == 429
                        ? " Limite de chamadas atingido; a nova " +
                          "tentativa é automática."
                        : "") + ErrorDetail(result.Body));
        PostSaleMessageSnapshot? sent = null;
        try
        {
            using var json = JsonDocument.Parse(result.Body);
            sent = ParsePostSaleMessage(json.RootElement);
        }
        catch (JsonException)
        {
            sent = null;
        }
        log.LogInformation(
            "Mensagem pós-venda do pack {PackId} aceita pelo " +
            "Mercado Livre ({Status}).",
            packId, result.Status);
        return sent is { MlMessageId.Length: > 0 }
            ? sent
            : new PostSaleMessageSnapshot(
                sent?.MlMessageId ?? "", sellerId, recipientUserId,
                clean, "sent",
                sent?.CreatedAt ?? DateTime.UtcNow, packId);
    }

    private static long Long(JsonElement el, string name) =>
        el.ValueKind == JsonValueKind.Object
        && el.TryGetProperty(name, out var v)
        && v.ValueKind == JsonValueKind.Number
        && v.TryGetInt64(out var number)
            ? number : 0;

    private static string IdText(JsonElement el, string name)
    {
        if (el.ValueKind != JsonValueKind.Object
            || !el.TryGetProperty(name, out var v))
            return "";
        return v.ValueKind switch
        {
            JsonValueKind.Number => v.GetRawText(),
            JsonValueKind.String => v.GetString() ?? "",
            _ => "",
        };
    }

    private static IReadOnlyList<PostSaleMessageSnapshot>
        ParsePostSaleMessages(JsonElement root)
    {
        var messages = new List<PostSaleMessageSnapshot>();
        JsonElement list = default;
        var found = root.ValueKind == JsonValueKind.Array
            && (list = root).ValueKind == JsonValueKind.Array;
        if (!found && root.ValueKind == JsonValueKind.Object)
            foreach (var name in new[] { "messages", "results" })
                if (root.TryGetProperty(name, out var candidate)
                    && candidate.ValueKind == JsonValueKind.Array)
                {
                    list = candidate;
                    found = true;
                    break;
                }
        if (!found)
        {
            var single = ParsePostSaleMessage(root);
            if (single is not null) messages.Add(single);
            return messages;
        }
        foreach (var item in list.EnumerateArray())
        {
            var message = ParsePostSaleMessage(item);
            if (message is not null) messages.Add(message);
        }
        return messages
            .OrderBy(message => message.CreatedAt)
            .ToList();
    }

    private static PostSaleMessageSnapshot? ParsePostSaleMessage(
        JsonElement el)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;
        var id = IdText(el, "id");
        var text = Str(el, "text");
        if (text.Length == 0
            && el.TryGetProperty("attachments", out var attachments)
            && attachments.ValueKind == JsonValueKind.Array
            && attachments.GetArrayLength() > 0)
            text = "Anexo enviado no Mercado Livre " +
                   "(abra a conversa lá para ver).";
        if (id.Length == 0 && text.Length == 0) return null;
        var sender = el.TryGetProperty("from", out var from)
            ? Long(from, "user_id") : 0;
        if (sender == 0) sender = Long(el, "from_user_id");
        var recipient = el.TryGetProperty("to", out var to)
            ? Long(to, "user_id") : 0;
        if (recipient == 0) recipient = Long(el, "to_user_id");
        var created = DateTime.UtcNow;
        var createdText = Str(el, "date_created");
        if (createdText.Length == 0
            && el.TryGetProperty("message_date", out var messageDate))
            createdText = Str(messageDate, "created") is { Length: > 0 } c
                ? c : Str(messageDate, "received");
        if (DateTime.TryParse(createdText, out var parsed))
            created = parsed.ToUniversalTime();
        return new PostSaleMessageSnapshot(
            id, sender, recipient, text, Str(el, "status"), created,
            IdText(el, "pack_id"), IdText(el, "order_id"));
    }

    private static IReadOnlyList<PostSaleUnreadSnapshot>
        ParseUnreadPostSale(JsonElement root, long sellerId)
    {
        var unread = new List<PostSaleUnreadSnapshot>();
        JsonElement list = default;
        var found = root.ValueKind == JsonValueKind.Array
            && (list = root).ValueKind == JsonValueKind.Array;
        if (!found && root.ValueKind == JsonValueKind.Object)
            foreach (var name in new[] { "results", "messages" })
                if (root.TryGetProperty(name, out var candidate)
                    && candidate.ValueKind == JsonValueKind.Array)
                {
                    list = candidate;
                    found = true;
                    break;
                }
        if (!found) return unread;
        foreach (var item in list.EnumerateArray())
        {
            var packId = IdText(item, "pack_id");
            if (packId.Length == 0)
                packId = PackIdFromResource(Str(item, "resource"));
            if (packId.Length == 0) continue;
            var count = Int(item, "count_unread");
            if (count == 0) count = Int(item, "unread_count");
            if (count == 0) count = Int(item, "count");
            unread.Add(new PostSaleUnreadSnapshot(
                packId, sellerId, Math.Max(count, 1)));
        }
        return unread;
    }

    private static string PackIdFromResource(string resource)
    {
        var parts = resource.Trim('/').Split('/');
        for (var i = 0; i + 1 < parts.Length; i++)
            if (parts[i] is "packs" or "pack")
                return parts[i + 1];
        return "";
    }

    public async Task<IReadOnlyList<DispatchTodayItemDto>>
        GetDispatchTodayAsync(
            Guid companyId, long mlUserId,
            CancellationToken ct = default)
    {
        var from = DateTime.UtcNow.AddDays(-30)
            .ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        var url = tokens.ApiBaseUrl + "/orders/search" +
            $"?seller={mlUserId}&order.status=paid" +
            "&order.date_closed.from=" + Uri.EscapeDataString(from) +
            "&sort=date_asc&limit=50&offset=0";
        var result = await SellerCallAsync(
            companyId,
            token => JsonRequest(HttpMethod.Get, url, token), ct);
        using var json = ParseOk(result, "a listagem de vendas concluídas");
        var items = new List<DispatchTodayItemDto>();
        if (!json.RootElement.TryGetProperty("results", out var orders)
            || orders.ValueKind != JsonValueKind.Array)
            return items;
        var firstShipment = true;
        foreach (var order in orders.EnumerateArray())
        {
            if (Str(order, "status") != "paid") continue;
            var shipping = order.TryGetProperty("shipping", out var ship)
                ? ship : default;
            var shipmentId = shipping.ValueKind == JsonValueKind.Object
                && shipping.TryGetProperty("id", out var shipId)
                    ? shipId.ToString() : "";
            var shipmentStatus = shipping.ValueKind == JsonValueKind.Object
                ? Str(shipping, "status") : "";
            var shipmentSubstatus = shipping.ValueKind == JsonValueKind.Object
                ? Str(shipping, "substatus") : "";
            if (shipmentStatus is "shipped" or "delivered"
                or "cancelled" or "not_delivered")
                continue;
            DateTime? handlingDeadline = null;
            if (shipmentId.Length > 0 && shipmentId != "0")
            {
                if (!firstShipment) await PaceAsync(ct);
                firstShipment = false;
                var shipmentUrl =
                    $"{tokens.ApiBaseUrl}/shipments/{shipmentId}";
                var shipmentResult = await SellerCallAsync(
                    companyId,
                    token =>
                    {
                        var request = JsonRequest(
                            HttpMethod.Get, shipmentUrl, token);
                        request.Headers.Add("x-format-new", "true");
                        return request;
                    }, ct);
                if (shipmentResult.Status is >= 200 and < 300)
                {
                    using var shipmentJson =
                        JsonDocument.Parse(shipmentResult.Body);
                    var root = shipmentJson.RootElement;
                    shipmentStatus = Str(root, "status") is
                        { Length: > 0 } status ? status : shipmentStatus;
                    shipmentSubstatus = Str(root, "substatus") is
                        { Length: > 0 } substatus
                            ? substatus : shipmentSubstatus;
                    handlingDeadline = HandlingDeadline(root);
                }
                else
                {
                    log.LogWarning(
                        "Envio {ShipmentId} não lido para despachar hoje " +
                        "({Status}); venda mantida na fila.",
                        shipmentId, shipmentResult.Status);
                }
            }
            if (shipmentStatus is "shipped" or "delivered"
                or "cancelled" or "not_delivered")
                continue;
            var buyer = order.TryGetProperty("buyer", out var buyerElement)
                ? Str(buyerElement, "nickname") : "";
            var buyerId = order.TryGetProperty("buyer", out var buyerIdEl)
                ? Long(buyerIdEl, "id") : 0;
            DateTime? dateClosed = null;
            if (DateTime.TryParse(Str(order, "date_closed"), out var closed))
                dateClosed = closed.ToUniversalTime();
            var orderId = order.TryGetProperty("id", out var orderIdElement)
                ? orderIdElement.ToString() : "";
            var packId = PostSaleMessageRules.PackIdOrOrderId(
                IdText(order, "pack_id"), orderId);
            if (!order.TryGetProperty("order_items", out var orderItems)
                || orderItems.ValueKind != JsonValueKind.Array)
                continue;
            foreach (var orderItem in orderItems.EnumerateArray())
            {
                var product = orderItem.TryGetProperty("item", out var item)
                    ? item : default;
                var quantity = Math.Max(1, Int(orderItem, "quantity"));
                var unitPrice = Dec(orderItem, "unit_price") ?? 0;
                var sku = product.ValueKind == JsonValueKind.Object
                    ? Str(product, "seller_sku") : "";
                if (sku.Length == 0
                    && product.ValueKind == JsonValueKind.Object)
                    sku = Str(product, "seller_custom_field");
                items.Add(new DispatchTodayItemDto(
                    orderId,
                    shipmentId,
                    buyer,
                    product.ValueKind == JsonValueKind.Object
                        ? Str(product, "title") : "",
                    product.ValueKind == JsonValueKind.Object
                        ? Str(product, "id") : "",
                    sku,
                    quantity,
                    unitPrice,
                    unitPrice * quantity,
                    Str(order, "status"),
                    shipmentStatus,
                    shipmentSubstatus,
                    handlingDeadline,
                    false,
                    dateClosed,
                    packId,
                    buyerId));
            }
        }
        return items;
    }


    public async Task<SalesStatusFetchDto> GetSalesStatusAsync(
        Guid companyId, long mlUserId, int periodDays,
        CancellationToken ct = default)
    {
        var days = Math.Clamp(periodDays, 1, 90);
        var from = DateTime.UtcNow.AddDays(-days)
            .ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        var items = new List<SalesStatusItemDto>();
        var totalOrders = 0;
        var fetchedOrders = 0;
        for (var offset = 0; offset < 200; offset += 50)
        {
            if (offset > 0) await PaceAsync(ct);
            var url = tokens.ApiBaseUrl + "/orders/search" +
                $"?seller={mlUserId}" +
                "&order.date_created.from=" + Uri.EscapeDataString(from) +
                $"&sort=date_desc&limit=50&offset={offset}";
            var result = await SellerCallAsync(
                companyId,
                token => JsonRequest(HttpMethod.Get, url, token), ct);
            using var json = ParseOk(result, "a listagem de vendas");
            var root = json.RootElement;
            if (root.TryGetProperty("paging", out var paging)
                && paging.ValueKind == JsonValueKind.Object)
                totalOrders = Int(paging, "total");
            if (!root.TryGetProperty("results", out var orders)
                || orders.ValueKind != JsonValueKind.Array
                || orders.GetArrayLength() == 0)
                break;
            fetchedOrders += orders.GetArrayLength();
            foreach (var order in orders.EnumerateArray())
                AddSalesStatusItems(order, items);
            if (fetchedOrders >= totalOrders) break;
        }
        return new SalesStatusFetchDto(
            items,
            Math.Max(totalOrders, fetchedOrders),
            totalOrders > fetchedOrders);
    }

    private static void AddSalesStatusItems(
        JsonElement order, List<SalesStatusItemDto> items)
    {
        var shipping = order.TryGetProperty("shipping", out var ship)
            ? ship : default;
        var shipmentId = shipping.ValueKind == JsonValueKind.Object
            && shipping.TryGetProperty("id", out var shipId)
                ? shipId.ToString() : "";
        var shipmentStatus = shipping.ValueKind == JsonValueKind.Object
            ? Str(shipping, "status") : "";
        var shipmentSubstatus = shipping.ValueKind == JsonValueKind.Object
            ? Str(shipping, "substatus") : "";
        var orderStatus = Str(order, "status");
        var buyer = order.TryGetProperty("buyer", out var buyerElement)
            ? Str(buyerElement, "nickname") : "";
        DateTime? dateCreated = null;
        if (DateTime.TryParse(Str(order, "date_created"), out var created))
            dateCreated = created.ToUniversalTime();
        DateTime? dateClosed = null;
        if (DateTime.TryParse(Str(order, "date_closed"), out var closed))
            dateClosed = closed.ToUniversalTime();
        var orderId = order.TryGetProperty("id", out var orderIdElement)
            ? orderIdElement.ToString() : "";
        if (!order.TryGetProperty("order_items", out var orderItems)
            || orderItems.ValueKind != JsonValueKind.Array)
            return;
        foreach (var orderItem in orderItems.EnumerateArray())
        {
            var product = orderItem.TryGetProperty("item", out var item)
                ? item : default;
            var quantity = Math.Max(1, Int(orderItem, "quantity"));
            var unitPrice = Dec(orderItem, "unit_price") ?? 0;
            var sku = product.ValueKind == JsonValueKind.Object
                ? Str(product, "seller_sku") : "";
            if (sku.Length == 0
                && product.ValueKind == JsonValueKind.Object)
                sku = Str(product, "seller_custom_field");
            items.Add(new SalesStatusItemDto(
                orderId,
                shipmentId,
                buyer,
                product.ValueKind == JsonValueKind.Object
                    ? Str(product, "title") : "",
                product.ValueKind == JsonValueKind.Object
                    ? Str(product, "id") : "",
                sku,
                quantity,
                unitPrice,
                unitPrice * quantity,
                orderStatus,
                shipmentStatus,
                shipmentSubstatus,
                SalesStatusCategory.Of(
                    orderStatus, shipmentStatus, shipmentSubstatus),
                dateCreated,
                dateClosed));
        }
    }

    private static DateTime? HandlingDeadline(JsonElement root)
    {
        string[] paths =
        [
            "estimated_handling_limit.date",
            "handling_deadline",
            "estimated_handling_deadline",
            "lead_time.estimated_handling_limit.date",
            "shipping_option.estimated_handling_limit.date",
            "shipping_option.estimated_delivery_time.handling",
        ];
        foreach (var path in paths)
        {
            var current = root;
            var found = true;
            foreach (var part in path.Split('.'))
            {
                if (current.ValueKind != JsonValueKind.Object
                    || !current.TryGetProperty(part, out current))
                {
                    found = false;
                    break;
                }
            }
            if (found
                && current.ValueKind == JsonValueKind.String
                && DateTime.TryParse(current.GetString(), out var parsed))
                return parsed.ToUniversalTime();
        }
        return null;
    }

    private static MlItemSnapshot? ParseItem(JsonElement el)
    {
        var mlId = Str(el, "id");
        if (mlId.Length == 0) return null;
        var status = Str(el, "status");
        var stage = status switch
        {
            "active" => "publicado",
            "paused" => "pausado",
            _ => "finalizado",
        };
        var catalogProductId = Str(el, "catalog_product_id");
        var sku = Str(el, "seller_custom_field");
        if (sku.Length == 0
            && el.TryGetProperty("attributes", out var attributes))
            foreach (var attribute in attributes.EnumerateArray())
                if (Str(attribute, "id") == "SELLER_SKU")
                    sku = Str(attribute, "value_name");
        DateTime? publishedAt = null;
        if (DateTime.TryParse(Str(el, "date_created"), out var created))
            publishedAt = created.ToUniversalTime();
        var stock = Int(el, "available_quantity");
        if (el.TryGetProperty("variations", out var variations)
            && variations.ValueKind == JsonValueKind.Array)
        {
            var variationStock = 0;
            foreach (var variation in variations.EnumerateArray())
                variationStock += Int(variation, "available_quantity");
            stock = Math.Max(stock, variationStock);
        }
        var title = Str(el, "title");
        if (title.Length == 0) title = Str(el, "family_name");
        return new MlItemSnapshot(
            mlId,
            title,
            Dec(el, "price") ?? 0,
            stock,
            sku,
            Str(el, "condition") == "used" ? "usado" : "novo",
            catalogProductId,
            catalogProductId.Length > 0,
            stage,
            Int(el, "sold_quantity"),
            publishedAt,
            el.TryGetProperty("seller_id", out var seller)
                && seller.ValueKind == JsonValueKind.Number
                ? seller.GetInt64() : 0);
    }
}
