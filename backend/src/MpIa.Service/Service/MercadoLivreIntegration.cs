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

    // Publish/pause/import in local mode stay simulated: the mock is a
    // development tool, it never pretends a real listing exists.
    public Task<PublishResult> PublishAdAsync(
        Ad ad, CancellationToken ct = default) =>
        Task.FromResult(new PublishResult(true,
            ad.MlId.Length > 0 ? ad.MlId
                : "MLB" + (1000000000 + Math.Abs(ad.Title.GetHashCode()) % 899999999),
            "Mercado Livre: publicação atualizada (integração local — sem chamada real)."));

    public Task<PublishResult> PauseAdAsync(
        string companyId, string mlId, CancellationToken ct = default) =>
        Task.FromResult(new PublishResult(true, mlId,
            "Mercado Livre: anúncio pausado (integração local — sem chamada real)."));

    public Task<IReadOnlyList<string>> ListSellerItemIdsAsync(
        string companyId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<string>>([]);

    public Task<IReadOnlyList<MlItemSnapshot>> GetItemsAsync(
        string companyId, IReadOnlyList<string> mlIds,
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<MlItemSnapshot>>([]);

    public Task<MlItemSnapshot?> GetItemAsync(
        string companyId, string mlId, CancellationToken ct = default) =>
        Task.FromResult<MlItemSnapshot?>(null);

    public Task<MlQuestionSnapshot?> GetQuestionAsync(
        string companyId, string mlQuestionId,
        CancellationToken ct = default) =>
        Task.FromResult<MlQuestionSnapshot?>(null);
}

/// <summary>
/// Real Mercado Livre API client. Seller operations use the company's
/// own token (MercadoLivreTokenService); catalog sheet search uses the
/// application token. Competitor prices/public search are NOT used:
/// the API answers 403 policy for regular apps — the signals are the
/// store's own listings, price suggestion and price_to_win.
/// Every call already passed the per-company rate limiter (decorator);
/// here, 429 waits Retry-After/backoff a bounded number of times and
/// 401 refreshes the seller token once before giving up.
/// </summary>
public sealed class MercadoLivreApiIntegrationService(
    IHttpClientFactory httpFactory,
    IConfiguration config,
    MercadoLivreTokenService tokens,
    ILogger<MercadoLivreApiIntegrationService> log)
    : IMercadoLivreIntegrationService
{
    public bool IsLocal => false;

    private string _appToken = "";
    private DateTime _appTokenExpiresAt = DateTime.MinValue;
    private readonly SemaphoreSlim _appTokenGate = new(1, 1);

    private int MaxRetriesOnRateLimit => Math.Clamp(
        config.GetValue("MercadoLivre:MaxRetriesOnRateLimit", 3), 0, 5);

    /// <summary>Internal pacing for the few operations that make more
    /// than one HTTP call inside a single limiter slot (scan pages,
    /// multiget batches, item+visits): spaces them at the per-company
    /// rate so import never floods the shared quota.</summary>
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

    /// <summary>One API call with the bounded 429 wait. The pacing
    /// limiter keeps 429 rare; this is the safety net for the shared
    /// Client ID quota, never a hammering retry loop.</summary>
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

    /// <summary>Seller call: on 401 the cached token is dropped and the
    /// call retried ONCE with a refreshed token. 403 is policy/scope —
    /// retrying does not change it, so it fails with a clear message.</summary>
    private async Task<(int Status, string Body)> SellerCallAsync(
        string companyId,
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
        string companyId, string query, int offset, int limit,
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
        // Sales come with the item itself; visits have their own
        // endpoint. A visits failure does not kill the sync of the ad:
        // sales still land and visits keep the last known value.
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
        string companyId, IReadOnlyList<SyncAdRow> ads,
        CancellationToken ct = default)
    {
        // Polling/reconciliation of received questions (the webhook is
        // the fast path; this catches what it missed). Only questions
        // whose ad is known locally can land — the rest wait for the
        // import/webhook to bring the ad in.
        // First ad wins on a duplicated ml_id (old demo seed has some):
        // a dictionary crash here would kill the whole sync.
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
                0, companyId, ad.Id, ad.Title, "", snapshot.MlQuestionId,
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
        string companyId, string mlQuestionId, CancellationToken ct = default)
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
        string companyId, string mlQuestionId, string answerText,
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
        // No suggestion is a normal answer (needs comparable sales),
        // not a sync failure.
        if (result.Status is 404 or 403) return null;
        using var json = ParseOk(result, "a sugestão de preço");
        return Dec(json.RootElement, "suggested_price")
            ?? Dec(json.RootElement, "price");
    }

    public async Task<PublishResult> PublishAdAsync(
        Ad ad, CancellationToken ct = default)
    {
        // Caller validated price > 0 and stock >= 1 (AdService).
        var description = ad.Notes.Length > 0 ? ad.Notes : ad.Title;
        if (ad.MlId.Length == 0)
        {
            // New listing. TODO: categoria/frete/fotos reais dependem do
            // cadastro completo da loja (category_id, pictures com URL
            // pública, shipping) — hoje vai o mínimo que a API aceita
            // para autopeças e o erro do ML volta claro para a tela.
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
            });
            var result = await SellerCallAsync(
                ad.CompanyId,
                token => JsonRequest(
                    HttpMethod.Post, tokens.ApiBaseUrl + "/items",
                    token, payload), ct);
            using var json = ParseOk(result, "a publicação do anúncio");
            var mlId = Str(json.RootElement, "id");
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
        });
        var updated = await SellerCallAsync(
            ad.CompanyId,
            token => JsonRequest(
                HttpMethod.Put, $"{tokens.ApiBaseUrl}/items/{ad.MlId}",
                token, update), ct);
        using var updateJson = ParseOk(updated, "a atualização do anúncio");
        await SendDescriptionAsync(ad.CompanyId, ad.MlId, description, ct);
        return new PublishResult(true, ad.MlId,
            "Mercado Livre: anúncio atualizado.");
    }

    private async Task SendDescriptionAsync(
        string companyId, string mlId, string description,
        CancellationToken ct)
    {
        // Description is a separate resource in the ML API. A failure
        // here does not undo the publication; it is logged for support.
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
        string companyId, string mlId, CancellationToken ct = default)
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

    public async Task<IReadOnlyList<string>> ListSellerItemIdsAsync(
        string companyId, CancellationToken ct = default)
    {
        // The seller id comes from the connection (via token service
        // scope in the caller); here /users/me resolves it with the
        // seller token itself — one call per import, not per page.
        var me = await SellerCallAsync(
            companyId,
            token => JsonRequest(
                HttpMethod.Get, tokens.ApiBaseUrl + "/users/me", token), ct);
        using var meJson = ParseOk(me, "a identificação da loja");
        var sellerId = meJson.RootElement.TryGetProperty("id", out var id)
            ? id.GetInt64() : 0;
        var ids = new List<string>();
        var scrollId = "";
        // search_type=scan walks past the offset ceiling (1000) with a
        // scroll cursor; the rate limiter paces every page.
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
        string companyId, IReadOnlyList<string> mlIds,
        CancellationToken ct = default)
    {
        // Multiget: at most 20 ids per call (API limit).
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
        string companyId, string mlId, CancellationToken ct = default)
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
            publishedAt);
    }
}
