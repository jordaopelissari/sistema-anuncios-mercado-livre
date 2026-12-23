using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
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
                return ((int)response.StatusCode, body);
            var retryAfter = response.Headers.RetryAfter?.Delta
                ?? response.Headers.RetryAfter?.Date - DateTimeOffset.UtcNow;
            var backoff = TimeSpan.FromSeconds(Math.Pow(2, attempt));
            var wait = retryAfter is { } asked && asked > backoff
                ? asked : backoff;
            wait += TimeSpan.FromMilliseconds(Random.Shared.Next(0, 500));
            log.LogWarning(
                "Mercado Livre respondeu 429; aguardando {WaitSeconds:0.0}s " +
                "antes da tentativa {Attempt} de {MaxRetries}.",
                wait.TotalSeconds, attempt + 2, MaxRetriesOnRateLimit + 1);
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
                    : ""));
        return JsonDocument.Parse(result.Body);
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
        var rows = new List<QuestionRow>();
        var url = tokens.ApiBaseUrl +
            "/my/received_questions/search?status=UNANSWERED" +
            "&sort_fields=date_created&sort_types=DESC&limit=50";
        var result = await SellerCallAsync(
            companyId,
            token => JsonRequest(HttpMethod.Get, url, token), ct);
        using var json = ParseOk(result, "a listagem de perguntas");
        if (!json.RootElement.TryGetProperty("questions", out var questions))
            return rows;
        foreach (var question in questions.EnumerateArray())
        {
            var snapshot = ParseQuestion(question);
            if (snapshot is null
                || !adByMlId.TryGetValue(snapshot.MlItemId, out var ad))
                continue;
            rows.Add(new QuestionRow(
                Guid.Empty, companyId, ad.Id, ad.Title, null, snapshot.MlQuestionId,
                snapshot.BuyerUsername, snapshot.QuestionText,
                snapshot.Status, snapshot.CreatedAt, DateTime.UtcNow,
                "", "", "", null));
        }
        return rows;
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
        var status = Str(el, "status") == "ANSWERED"
            ? "answered" : "pending";
        return new MlQuestionSnapshot(
            id, Str(el, "item_id"), buyer, Str(el, "text"),
            status, created);
    }

    public async Task<MlQuestionSnapshot?> GetQuestionAsync(
        Guid companyId, string mlQuestionId, CancellationToken ct = default)
    {
        var url = $"{tokens.ApiBaseUrl}/questions/{mlQuestionId}";
        var result = await SellerCallAsync(
            companyId,
            token => JsonRequest(HttpMethod.Get, url, token), ct);
        if (result.Status == 404) return null;
        using var json = ParseOk(result, "a consulta da pergunta");
        return ParseQuestion(json.RootElement);
    }

    public async Task AnswerQuestionAsync(
        Guid companyId, string mlQuestionId, string answerText,
        CancellationToken ct = default)
    {
        var payload = JsonSerializer.Serialize(new
        {
            question_id = long.TryParse(mlQuestionId, out var numericId)
                ? (object)numericId : mlQuestionId,
            text = answerText,
        });
        var url = tokens.ApiBaseUrl + "/answers";
        var result = await SellerCallAsync(
            companyId,
            token => JsonRequest(HttpMethod.Post, url, token, payload), ct);
        using var json = ParseOk(result, "o envio da resposta");
    }

    public async Task<decimal?> GetPriceSuggestionAsync(
        SyncAdRow ad, CancellationToken ct = default)
    {
        if (ad.MlId.Length == 0) return null;
        var url = $"{tokens.ApiBaseUrl}/suggestions/items/{ad.MlId}/details";
        var result = await SellerCallAsync(
            ad.CompanyId,
            token => JsonRequest(HttpMethod.Get, url, token), ct);

        if (result.Status is 404 or 403) return null;
        using var json = ParseOk(result, "a sugestão de preço");
        return Dec(json.RootElement, "suggested_price")
            ?? Dec(json.RootElement, "price");
    }

    public async Task<PublishResult> PublishAdAsync(
        AdDto ad, CancellationToken ct = default)
    {

        var description = ad.Notes.Length > 0 ? ad.Notes : ad.Title;
        if (ad.MlId.Length == 0)
        {

            var payload = JsonSerializer.Serialize(new Dictionary<string, object?>
            {
                ["title"] = ad.Title,
                ["category_id"] = config["MercadoLivre:DefaultCategoryId"]
                    ?? "MLB1747",
                ["price"] = ad.Price ?? 0,
                ["currency_id"] = "BRL",
                ["available_quantity"] = ad.Stock ?? 1,
                ["buying_mode"] = "buy_it_now",
                ["condition"] = ad.Condition == "usado" ? "used" : "new",
                ["listing_type_id"] = config["MercadoLivre:ListingTypeId"]
                    ?? "gold_special",
                ["seller_custom_field"] = ad.Sku,
                ["catalog_product_id"] = ad.CatalogListing
                    && ad.CatalogProductId.Length > 0
                    ? ad.CatalogProductId : null,
                ["pictures"] = await PictureSourcesAsync(ad, ct),
            });
            var result = await SellerCallAsync(
                ad.CompanyId,
                token => JsonRequest(
                    HttpMethod.Post, tokens.ApiBaseUrl + "/items",
                    token, payload), ct);
            using var json = ParseOk(result, "a publicação do anúncio");
            var mlId = Str(json.RootElement, "id");
            await CapturePictureUrlAsync(ad, mlId, ct);
            await SendDescriptionAsync(ad.CompanyId, mlId, description, ct);
            return new PublishResult(true, mlId,
                "Mercado Livre: anúncio publicado.");
        }
        var update = JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["title"] = ad.Title,
            ["price"] = ad.Price ?? 0,
            ["available_quantity"] = ad.Stock ?? 1,
            ["status"] = "active",
            ["pictures"] = await PictureSourcesAsync(ad, ct),
        });
        var updated = await SellerCallAsync(
            ad.CompanyId,
            token => JsonRequest(
                HttpMethod.Put, $"{tokens.ApiBaseUrl}/items/{ad.MlId}",
                token, update), ct);
        using var updateJson = ParseOk(updated, "a atualização do anúncio");
        await CapturePictureUrlAsync(ad, ad.MlId, ct);
        await SendDescriptionAsync(ad.CompanyId, ad.MlId, description, ct);
        return new PublishResult(true, ad.MlId,
            "Mercado Livre: anúncio atualizado.");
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
        var baseUrl = (config["Api:BaseUrl"]
            ?? "https://api.farolml.com.br").TrimEnd('/');
        return new[] { new { source = $"{baseUrl}/api/v1/files/{key}" } };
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

        for (var page = 0; page < 1000; page++)
        {
            var url = $"{tokens.ApiBaseUrl}/users/{sellerId}/items/search" +
                "?search_type=scan&limit=100" +
                (scrollId.Length > 0
                    ? "&scroll_id=" + Uri.EscapeDataString(scrollId) : "");
            var result = await SellerCallAsync(
                companyId,
                token => JsonRequest(HttpMethod.Get, url, token), ct);
            using var json = ParseOk(result, "a listagem de anúncios da loja");
            var root = json.RootElement;
            var pageIds = new List<string>();
            if (root.TryGetProperty("results", out var results))
                foreach (var item in results.EnumerateArray())
                    if (item.GetString() is { Length: > 0 } itemId)
                        pageIds.Add(itemId);
            ids.AddRange(pageIds);
            scrollId = Str(root, "scroll_id");
            if (pageIds.Count == 0 || scrollId.Length == 0) break;
            await PaceAsync(ct);
        }
        return ids;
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
            var url = tokens.ApiBaseUrl + "/items?ids=" +
                string.Join(",", batch.Select(Uri.EscapeDataString));
            var result = await SellerCallAsync(
                companyId,
                token => JsonRequest(HttpMethod.Get, url, token), ct);
            using var json = ParseOk(result, "a leitura dos anúncios");
            foreach (var entry in json.RootElement.EnumerateArray())
            {
                if (Int(entry, "code") != 200) continue;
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
        if (result.Status == 404) return null;
        using var json = ParseOk(result, "a leitura do anúncio");
        return ParseItem(json.RootElement);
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
            DateTime? dateClosed = null;
            if (DateTime.TryParse(Str(order, "date_closed"), out var closed))
                dateClosed = closed.ToUniversalTime();
            var orderId = order.TryGetProperty("id", out var orderIdElement)
                ? orderIdElement.ToString() : "";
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
                    dateClosed));
            }
        }
        return items;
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
        return new MlItemSnapshot(
            mlId,
            Str(el, "title"),
            Dec(el, "price") ?? 0,
            Int(el, "available_quantity"),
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
