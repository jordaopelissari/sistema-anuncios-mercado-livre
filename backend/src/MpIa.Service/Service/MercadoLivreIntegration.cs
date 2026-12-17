using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MpIa.Domain;

namespace MpIa.Service;

// ─────────────────────────────────────────────────────────────────────────────
// Mercado Livre integration: ONE contract (IMercadoLivreIntegrationService),
// two implementations. MercadoLivre:UseLocalIntegration = true (default)
// runs the local/mock implementation below — seed-backed data in the same
// shapes the real API returns, no call leaves the machine. false runs the
// real API client. The real API does NOT deliver competitor prices or a
// median (public search and catalog offers answer 403 policy for regular
// apps): catalog dispute (price_to_win) and own-ad metrics are the signals
// this integration is built on.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>Shared catalog-search rules for the local mock and the real
/// API client: a search must carry a real word, and results are always
/// one bounded page — never the whole catalog at once.</summary>
internal static class CatalogSheetSearchRules
{
    public const string ShortQueryMessage =
        "Digite pelo menos uma palavra com 3 ou mais letras para buscar a ficha.";

    public static string[] ValidateAndTokenize(string query)
    {
        var tokens = Tokenize(query)
            .Where(token => token.Length >= 3)
            .Distinct()
            .ToArray();
        if (tokens.Length == 0)
            throw new AppException(ShortQueryMessage);
        return tokens;
    }

    public static (int Offset, int Limit) Page(int offset, int limit) =>
        (Math.Max(0, offset), Math.Clamp(limit, 1, 50));

    public static int Score(
        CatalogSheetDto sheet, string[] tokens)
    {
        var title = Normalize(sheet.Title);
        var attributes = Normalize(sheet.Attributes);
        var partNumber = Normalize(sheet.PartNumber);
        var phrase = string.Join(" ", tokens);
        var score = title.Contains(phrase) ? 100 : 0;
        var matched = 0;
        foreach (var token in tokens)
        {
            var tokenScore = 0;
            if (title.Contains(token)) tokenScore += 10;
            if (partNumber.Contains(token)) tokenScore += 8;
            if (attributes.Contains(token)) tokenScore += 4;
            if (tokenScore > 0) matched++;
            score += tokenScore;
        }
        if (matched == tokens.Length) score += 25;
        return score;
    }

    public static string Slug(string value) =>
        string.Join("-", Tokenize(value));

    public static string Normalize(string value)
    {
        var decomposed = (value ?? "").Normalize(NormalizationForm.FormD);
        var chars = decomposed
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c)
                != UnicodeCategory.NonSpacingMark)
            .ToArray();
        return new string(chars)
            .Normalize(NormalizationForm.FormC)
            .ToLowerInvariant();
    }

    private static string[] Tokenize(string value)
    {
        var normalized = Normalize(value);
        var separators = normalized
            .Where(c => !char.IsLetterOrDigit(c))
            .Distinct()
            .ToArray();
        return normalized.Split(
            separators, StringSplitOptions.RemoveEmptyEntries);
    }
}

/// <summary>Local/mock integration: deterministic demo data.</summary>
public sealed class LocalMercadoLivreIntegrationService
    : IMercadoLivreIntegrationService
{
    public bool IsLocal => true;

    // 105 demo sheets: the 8 originals (including the four buy-box
    // scenarios, coherent with the demo SKUs and the seed) plus 97
    // generated auto-parts variants, so search + pagination behave
    // like the real catalog instead of returning a handful of rows.
    private static readonly CatalogSheetDto[] Sheets = BuildSheets();

    private static CatalogSheetDto[] BuildSheets()
    {
        var sheets = new List<CatalogSheetDto>
        {
            new("MLB-CATALOG-MONROE-ONIX",
                "Amortecedor Traseiro Monroe Onix / Prisma 2013 a 2019",
                "amortecedor", "novo", "MONROE-ONIX-TR", "",
                "Marca: Monroe · Posição: traseiro · Tipo: a gás", true),
            new("MLB-CATALOG-MONROE-DIREITO",
                "Amortecedor Dianteiro Direito Monroe Gol / Voyage G5 a G8",
                "amortecedor-diant", "novo", "MONROE-GOL-DD", "",
                "Marca: Monroe · Posição: dianteiro direito · Tipo: a gás", true),
            new("MLB-CATALOG-MONROE-ESQUERDO",
                "Amortecedor Dianteiro Esquerdo Monroe Gol / Voyage G5 a G8",
                "amortecedor-diant", "novo", "MONROE-GOL-DE", "",
                "Marca: Monroe · Posição: dianteiro esquerdo · Tipo: a gás", true),
            new("MLB-CATALOG-BATERIA-BOSCH-60",
                "Bateria Bosch S6X 60D 12V 60Ah Livre de Manutenção",
                "bateria", "novo", "BOSCH-S6X-60D", "",
                "Marca: Bosch · Capacidade: 60Ah · Tensão: 12V", true),
            new("MLB-CATALOG-PASTILHA-FREIO",
                "Pastilha de Freio Dianteira — jogo com 4 peças",
                "pastilha", "novo", "PST-FRT-JG4", "",
                "Posição: dianteira · Jogo com 4 peças", true),
            new("MLB-CATALOG-BOMBA-UNIVERSAL",
                "Bomba de Combustível Elétrica Universal 3 Bar",
                "bomba", "novo", "BMB-UNV-3BAR", "",
                "Pressão: 3 bar · Universal flex", true),
            new("MLB-CATALOG-FILTRO-OLEO",
                "Filtro de Óleo Fram PH4967 — linha leve",
                "", "novo", "FRAM-PH4967", "",
                "Marca: Fram · Rosca: 3/4-16", true),
            new("MLB-CATALOG-KIT-EMBREAGEM-LUK",
                "Kit Embreagem Luk Palio / Siena 1.0 Fire",
                "embreagem", "novo", "LUK-PALIO-FIRE", "",
                "Marca: Luk · Com atuador hidráulico", true),
        };

        var onix = (Name: "Onix / Prisma", Years: "2013 a 2019");
        var gol = (Name: "Gol / Voyage", Years: "2013 a 2023");
        var palio = (Name: "Palio / Siena", Years: "2012 a 2017");
        var hb20 = (Name: "HB20", Years: "2013 a 2019");
        var corolla = (Name: "Corolla", Years: "2015 a 2019");

        void Add(
            string title, string photoKey, string partNumber,
            string attributes) =>
            sheets.Add(new CatalogSheetDto(
                "MLB-CATALOG-" + CatalogSheetSearchRules.Slug(title)
                    .ToUpperInvariant(),
                title, photoKey, "novo", partNumber, "", attributes, true));

        string Part(string brand, string category) =>
            $"{CatalogSheetSearchRules.Slug(brand).ToUpperInvariant()}-" +
            $"{category}-{sheets.Count + 1:000}";

        // Amortecedores: 3 marcas × 3 posições × 2 aplicações = 18.
        foreach (var brand in new[] { "Monroe", "Cofap", "Nakata" })
        foreach (var position in new[]
            { "Traseiro", "Dianteiro Direito", "Dianteiro Esquerdo" })
        foreach (var app in new[] { palio, hb20 })
            Add(
                $"Amortecedor {position} {brand} {app.Name} {app.Years}",
                position == "Traseiro" ? "amortecedor" : "amortecedor-diant",
                Part(brand, "AMT"),
                $"Marca: {brand} · Posição: {position.ToLowerInvariant()} · " +
                $"Aplicação: {app.Name} · Anos: {app.Years} · Tipo: a gás");

        // Pastilhas: 3 marcas × 4 aplicações = 12.
        foreach (var brand in new[] { "Fras-le", "Cobreq", "TRW" })
        foreach (var app in new[] { onix, gol, hb20, corolla })
            Add(
                $"Pastilha de Freio Dianteira {brand} {app.Name} {app.Years} — jogo com 4 peças",
                "pastilha", Part(brand, "PST"),
                $"Marca: {brand} · Posição: dianteira · Aplicação: {app.Name} · Anos: {app.Years}");

        // Filtros: 3 tipos × 2 marcas × 2 aplicações = 12.
        foreach (var kind in new[] { "Óleo", "Ar do Motor", "Combustível" })
        foreach (var brand in new[] { "Fram", "Mann" })
        foreach (var app in new[] { onix, gol })
            Add(
                $"Filtro de {kind} {brand} {app.Name} {app.Years}",
                "", Part(brand, "FLT"),
                $"Marca: {brand} · Tipo: {kind.ToLowerInvariant()} · Aplicação: {app.Name} · Anos: {app.Years}");

        // Velas: 2 marcas × 4 aplicações = 8.
        foreach (var brand in new[] { "NGK", "Bosch" })
        foreach (var app in new[] { onix, gol, hb20, corolla })
            Add(
                $"Vela de Ignição {brand} {app.Name} {app.Years} — jogo com 4 peças",
                "", Part(brand, "VEL"),
                $"Marca: {brand} · Aplicação: {app.Name} · Anos: {app.Years} · Jogo com 4 peças");

        // Correias: 3 marcas × 3 aplicações = 9.
        foreach (var brand in new[] { "Gates", "Dayco", "Continental" })
        foreach (var app in new[] { onix, gol, palio })
            Add(
                $"Kit Correia Dentada {brand} {app.Name} {app.Years}",
                "correia", Part(brand, "COR"),
                $"Marca: {brand} · Aplicação: {app.Name} · Anos: {app.Years} · Com tensionador");

        // Rolamentos: 3 marcas × 3 aplicações = 9.
        foreach (var brand in new[] { "SKF", "NSK", "FAG" })
        foreach (var app in new[] { onix, gol, hb20 })
            Add(
                $"Rolamento de Roda Dianteiro {brand} {app.Name} {app.Years}",
                "", Part(brand, "ROL"),
                $"Marca: {brand} · Posição: dianteiro · Aplicação: {app.Name} · Anos: {app.Years}");

        // Sensores: 3 marcas × 3 aplicações = 9.
        foreach (var brand in new[] { "Bosch", "Delphi", "Magneti Marelli" })
        foreach (var app in new[] { onix, gol, hb20 })
            Add(
                $"Sensor de Oxigênio {brand} {app.Name} {app.Years}",
                "", Part(brand, "SEN"),
                $"Marca: {brand} · Aplicação: {app.Name} · Anos: {app.Years} · Flex");

        // Faróis novos: 2 lados × 2 marcas × 2 aplicações = 8.
        foreach (var side in new[] { "Direito", "Esquerdo" })
        foreach (var brand in new[] { "Arteb", "TYC" })
        foreach (var app in new[] { onix, gol })
            Add(
                $"Farol Principal {side} {brand} {app.Name} {app.Years} — novo",
                "farol", Part(brand, "FAR"),
                $"Marca: {brand} · Lado: {side.ToLowerInvariant()} · Aplicação: {app.Name} · Anos: {app.Years}");

        // Baterias, bombas e embreagens: 4 de cada = 12.
        foreach (var (brand, capacity, app) in new[]
        {
            ("Moura", "50Ah", onix), ("Moura", "70Ah", corolla),
            ("Heliar", "60Ah", gol), ("Heliar", "70Ah", hb20),
        })
            Add(
                $"Bateria {brand} 12V {capacity} {app.Name} {app.Years}",
                "bateria", Part(brand, "BAT"),
                $"Marca: {brand} · Capacidade: {capacity} · Tensão: 12V · Aplicação: {app.Name}");
        foreach (var (brand, app) in new[]
        {
            ("Bosch", onix), ("Bosch", gol),
            ("Delphi", hb20), ("Magneti Marelli", palio),
        })
            Add(
                $"Bomba de Combustível {brand} {app.Name} {app.Years}",
                "bomba", Part(brand, "BMB"),
                $"Marca: {brand} · Aplicação: {app.Name} · Anos: {app.Years} · Flex");
        foreach (var (brand, app) in new[]
        {
            ("Luk", onix), ("Luk", gol), ("Sachs", hb20), ("Sachs", corolla),
        })
            Add(
                $"Kit Embreagem {brand} {app.Name} {app.Years}",
                "embreagem", Part(brand, "EMB"),
                $"Marca: {brand} · Aplicação: {app.Name} · Anos: {app.Years} · Com platô e disco");

        return [.. sheets];
    }

    public Task<CatalogSheetSearchResultDto> SearchCatalogSheetsAsync(
        string companyId, string query, int offset, int limit,
        CancellationToken ct = default)
    {
        var tokens = CatalogSheetSearchRules.ValidateAndTokenize(query);
        var (pageOffset, pageLimit) =
            CatalogSheetSearchRules.Page(offset, limit);
        var matches = Sheets
            .Select(sheet => (
                Sheet: sheet,
                Score: CatalogSheetSearchRules.Score(sheet, tokens)))
            .Where(match => match.Score > 0)
            .OrderByDescending(match => match.Score)
            .ThenBy(match => match.Sheet.Title, StringComparer.OrdinalIgnoreCase)
            .Select(match => match.Sheet)
            .ToList();
        IReadOnlyList<CatalogSheetDto> page = matches
            .Skip(pageOffset)
            .Take(pageLimit)
            .ToList();
        return Task.FromResult(new CatalogSheetSearchResultDto(
            page, matches.Count, pageOffset, pageLimit));
    }

    public Task<CompetitionDto> GetCompetitionAsync(
        SyncAdRow ad, CancellationToken ct = default)
    {
        // Deterministic scenarios keyed by the demo catalog sheets; any
        // other catalog ad competes slightly above the winning price.
        var now = DateTime.UtcNow;
        var dto = ad.CatalogProductId switch
        {
            "MLB-CATALOG-BATERIA-BOSCH-60" => new CompetitionDto(
                ad.Id, ad.CatalogProductId, "winning", null, ad.Price,
                0.62, 0, [], "Sua loja", ad.Price, now),
            "MLB-CATALOG-PASTILHA-FREIO" => new CompetitionDto(
                ad.Id, ad.CatalogProductId, "sharing_first_place",
                ad.Price, ad.Price, 0.34, 2, [], "Sua loja", ad.Price, now),
            "MLB-CATALOG-BOMBA-UNIVERSAL" => new CompetitionDto(
                ad.Id, ad.CatalogProductId, "listed", null, ad.Price,
                0.03, 0, ["frete_gratis", "full"], "AUTOPECAS_CENTRAL",
                Math.Round(ad.Price * 0.91m, 2), now),
            _ => new CompetitionDto(
                ad.Id, ad.CatalogProductId, "competing",
                Math.Round(ad.Price * 0.94m, 2), ad.Price,
                0.18, 0, ["frete_gratis"], "STAND_DAS_PECAS_CONCORRENTE",
                Math.Round(ad.Price * 0.93m, 2), now),
        };
        return Task.FromResult(dto);
    }

    public Task<(int Visits, int SalesCount)> GetAdMetricsAsync(
        SyncAdRow ad, CancellationToken ct = default)
    {
        // Visits grow a little each sync, like a live listing; sales only
        // move for ads that already sell.
        var visits = ad.Visits + 3 + ad.Id % 7;
        var sales = ad.SalesCount + (ad.SalesCount > 0 && ad.Id % 3 == 0 ? 1 : 0);
        return Task.FromResult((visits, sales));
    }

    public Task<IReadOnlyList<QuestionRow>> FetchQuestionsAsync(
        string companyId, IReadOnlyList<SyncAdRow> ads,
        CancellationToken ct = default) =>
        // Demo questions come from sp_ml_local_seed_demo; the local sync
        // does not invent new buyer questions on every run.
        Task.FromResult<IReadOnlyList<QuestionRow>>([]);

    public Task AnswerQuestionAsync(
        string companyId, string mlQuestionId, string answerText,
        CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task<decimal?> GetPriceSuggestionAsync(
        SyncAdRow ad, CancellationToken ct = default)
    {
        // Suggestion exists only sometimes outside the catalog, exactly
        // like the real API (it needs comparable sales).
        if (!ad.CatalogListing && ad.Id % 3 == 0)
            return Task.FromResult<decimal?>(null);
        return Task.FromResult<decimal?>(Math.Round(ad.Price * 0.9m, 2));
    }
}

/// <summary>
/// Real Mercado Livre API client (skeleton, not exercised while
/// UseLocalIntegration is true). OAuth client_credentials for catalog
/// reads; seller operations need the company's authorization_code token,
/// which arrives with the store-connection flow — until then they fail
/// with a clear message instead of calling the API half-configured.
/// </summary>
public sealed class MercadoLivreApiIntegrationService(
    IHttpClientFactory httpFactory,
    IConfiguration config,
    ILogger<MercadoLivreApiIntegrationService> log)
    : IMercadoLivreIntegrationService
{
    public bool IsLocal => false;

    private string _accessToken = "";
    private DateTime _tokenExpiresAt = DateTime.MinValue;

    private string ClientId => config["MercadoLivre:ClientId"] ?? "";
    private string ClientSecret => config["MercadoLivre:ClientSecret"] ?? "";
    private string RedirectUri =>
        config["MercadoLivre:RedirectUri"] ?? "https://httpbin.org/post";

    private int MaxRetriesOnRateLimit => Math.Clamp(
        config.GetValue("MercadoLivre:MaxRetriesOnRateLimit", 3), 0, 5);

    /// <summary>Sends one API request; on 429 it waits what the API asks
    /// (Retry-After) or backs off exponentially with jitter, a bounded
    /// number of times — never a retry loop hammering a quota that is
    /// already exhausted. The pacing limiter keeps 429 rare; this is
    /// the safety net for when the shared quota still answers 429.</summary>
    private async Task<HttpResponseMessage> SendWithRetryAsync(
        Func<HttpRequestMessage> buildRequest, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            using var http = httpFactory.CreateClient("mercadolivre");
            using var request = buildRequest();
            var response = await http.SendAsync(request, ct);
            if ((int)response.StatusCode != 429
                || attempt >= MaxRetriesOnRateLimit)
                return response;
            var retryAfter = response.Headers.RetryAfter?.Delta
                ?? response.Headers.RetryAfter?.Date - DateTimeOffset.UtcNow;
            var backoff = TimeSpan.FromSeconds(Math.Pow(2, attempt));
            var wait = retryAfter is { } asked && asked > backoff
                ? asked
                : backoff;
            wait += TimeSpan.FromMilliseconds(Random.Shared.Next(0, 500));
            log.LogWarning(
                "Mercado Livre respondeu 429; aguardando {WaitSeconds:0.0}s " +
                "antes da tentativa {Attempt} de {MaxRetries}.",
                wait.TotalSeconds, attempt + 2, MaxRetriesOnRateLimit + 1);
            response.Dispose();
            await Task.Delay(wait, ct);
        }
    }

    private void EnsureConfigured()
    {
        if (string.IsNullOrWhiteSpace(ClientId)
            || string.IsNullOrWhiteSpace(ClientSecret))
            throw new AppException(
                "Integração real do Mercado Livre sem ClientId/ClientSecret: " +
                "preencha por variável de ambiente ou volte " +
                "MercadoLivre:UseLocalIntegration para true.");
    }

    private async Task<string> GetAppTokenAsync(CancellationToken ct)
    {
        EnsureConfigured();
        if (_accessToken.Length > 0 && DateTime.UtcNow < _tokenExpiresAt)
            return _accessToken;
        using var response = await SendWithRetryAsync(
            () => new HttpRequestMessage(
                HttpMethod.Post, "https://api.mercadolibre.com/oauth/token")
            {
                Content = new FormUrlEncodedContent(
                    new Dictionary<string, string>
                    {
                        ["grant_type"] = "client_credentials",
                        ["client_id"] = ClientId,
                        ["client_secret"] = ClientSecret,
                    }),
            }, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new AppException(
                $"Mercado Livre recusou o token do aplicativo ({(int)response.StatusCode}).");
        using var json = JsonDocument.Parse(body);
        _accessToken = json.RootElement.GetProperty("access_token").GetString() ?? "";
        var expiresIn = json.RootElement.TryGetProperty("expires_in", out var e)
            ? e.GetInt32() : 21600;
        _tokenExpiresAt = DateTime.UtcNow.AddSeconds(Math.Max(60, expiresIn - 300));
        return _accessToken;
    }

    /// <summary>Exchanges the seller authorization code for tokens. The
    /// caller (store-connection flow) persists the refresh token
    /// encrypted per company; it never reaches the front.</summary>
    public async Task<(string AccessToken, string RefreshToken, int ExpiresIn)>
        ExchangeAuthorizationCodeAsync(string code, CancellationToken ct = default)
    {
        EnsureConfigured();
        using var response = await SendWithRetryAsync(
            () => new HttpRequestMessage(
                HttpMethod.Post, "https://api.mercadolibre.com/oauth/token")
            {
                Content = new FormUrlEncodedContent(
                    new Dictionary<string, string>
                    {
                        ["grant_type"] = "authorization_code",
                        ["client_id"] = ClientId,
                        ["client_secret"] = ClientSecret,
                        ["code"] = code,
                        ["redirect_uri"] = RedirectUri,
                    }),
            }, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new AppException(
                $"Mercado Livre recusou a troca do código ({(int)response.StatusCode}).");
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        return (
            root.GetProperty("access_token").GetString() ?? "",
            root.TryGetProperty("refresh_token", out var r)
                ? r.GetString() ?? "" : "",
            root.TryGetProperty("expires_in", out var e) ? e.GetInt32() : 21600);
    }

    private async Task<JsonDocument> GetJsonAsync(string url, CancellationToken ct)
    {
        var token = await GetAppTokenAsync(ct);
        using var response = await SendWithRetryAsync(
            () =>
            {
                var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Authorization =
                    new AuthenticationHeaderValue("Bearer", token);
                return request;
            }, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new AppException(
                $"Mercado Livre respondeu {(int)response.StatusCode} em {url}.");
        return JsonDocument.Parse(body);
    }

    private static string Str(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() ?? "" : "";

    private static decimal? Dec(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number
            ? v.GetDecimal() : null;

    public async Task<CatalogSheetSearchResultDto> SearchCatalogSheetsAsync(
        string companyId, string query, int offset, int limit,
        CancellationToken ct = default)
    {
        // Same contract as the local mock: a real word is required and
        // the answer is one bounded page with the total match count.
        CatalogSheetSearchRules.ValidateAndTokenize(query);
        var (pageOffset, pageLimit) =
            CatalogSheetSearchRules.Page(offset, limit);
        var url = "https://api.mercadolibre.com/products/search?site_id=MLB" +
            $"&offset={pageOffset}&limit={pageLimit}&q=" +
            Uri.EscapeDataString(query ?? "");
        using var json = await GetJsonAsync(url, ct);
        var sheets = new List<CatalogSheetDto>();
        if (json.RootElement.TryGetProperty("results", out var results))
            foreach (var item in results.EnumerateArray())
                sheets.Add(new CatalogSheetDto(
                    Str(item, "id"), Str(item, "name"), "", "novo", "", "",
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
        var url = $"https://api.mercadolibre.com/items/{ad.MlId}/price_to_win?version=v2";
        using var json = await GetJsonAsync(url, ct);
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
            root.TryGetProperty("competitors_sharing_first_place", out var rivals)
                && rivals.ValueKind == JsonValueKind.Number
                ? rivals.GetInt32() : 0,
            boosts, "", null, DateTime.UtcNow);
    }

    public Task<(int Visits, int SalesCount)> GetAdMetricsAsync(
        SyncAdRow ad, CancellationToken ct = default) =>
        // TODO: visitas/vendas reais exigem o token do vendedor autorizado.
        throw new AppException(
            "Métricas reais exigem a loja autorizada (authorization_code).");

    public Task<IReadOnlyList<QuestionRow>> FetchQuestionsAsync(
        string companyId, IReadOnlyList<SyncAdRow> ads,
        CancellationToken ct = default) =>
        // TODO: GET /my/received_questions/search com o token do vendedor.
        throw new AppException(
            "Perguntas reais exigem a loja autorizada (authorization_code).");

    public async Task AnswerQuestionAsync(
        string companyId, string mlQuestionId, string answerText,
        CancellationToken ct = default)
    {
        EnsureConfigured();
        var token = await GetAppTokenAsync(ct);
        var payload = JsonSerializer.Serialize(new
        {
            question_id = mlQuestionId,
            text = answerText,
        });
        using var response = await SendWithRetryAsync(
            () =>
            {
                var request = new HttpRequestMessage(
                    HttpMethod.Post, "https://api.mercadolibre.com/answers");
                request.Headers.Authorization =
                    new AuthenticationHeaderValue("Bearer", token);
                request.Content = new StringContent(
                    payload, Encoding.UTF8, "application/json");
                return request;
            }, ct);
        if (!response.IsSuccessStatusCode)
            throw new AppException(
                $"Mercado Livre recusou a resposta ({(int)response.StatusCode}).");
    }

    public async Task<decimal?> GetPriceSuggestionAsync(
        SyncAdRow ad, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(ad.MlId)) return null;
        var url = $"https://api.mercadolibre.com/suggestions/items/{ad.MlId}/details";
        using var json = await GetJsonAsync(url, ct);
        return Dec(json.RootElement, "suggested_price")
            ?? Dec(json.RootElement, "price");
    }
}
