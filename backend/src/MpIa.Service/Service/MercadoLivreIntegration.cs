using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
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

/// <summary>Local/mock integration: deterministic demo data.</summary>
public sealed class LocalMercadoLivreIntegrationService
    : IMercadoLivreIntegrationService
{
    public bool IsLocal => true;

    private static readonly CatalogSheetDto[] Sheets =
    [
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
            "correia", "novo", "FRAM-PH4967", "",
            "Marca: Fram · Rosca: 3/4-16", true),
        new("MLB-CATALOG-KIT-EMBREAGEM-LUK",
            "Kit Embreagem Luk Palio / Siena 1.0 Fire",
            "embreagem", "novo", "LUK-PALIO-FIRE", "",
            "Marca: Luk · Com atuador hidráulico", true),
    ];

    public Task<IReadOnlyList<CatalogSheetDto>> SearchCatalogSheetsAsync(
        string query, CancellationToken ct = default)
    {
        var tokens = (query ?? "").ToLowerInvariant()
            .Split([' ', '/', '-'], StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t.Length > 2).ToArray();
        IReadOnlyList<CatalogSheetDto> result = tokens.Length == 0
            ? Sheets
            : Sheets.Where(sheet => tokens.Any(token =>
                sheet.Title.ToLowerInvariant().Contains(token)
                || sheet.Attributes.ToLowerInvariant().Contains(token)
                || sheet.PartNumber.ToLowerInvariant().Contains(token)))
                .ToList();
        return Task.FromResult(result);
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
        string mlQuestionId, string answerText, CancellationToken ct = default) =>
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
    IConfiguration config) : IMercadoLivreIntegrationService
{
    public bool IsLocal => false;

    private string _accessToken = "";
    private DateTime _tokenExpiresAt = DateTime.MinValue;

    private string ClientId => config["MercadoLivre:ClientId"] ?? "";
    private string ClientSecret => config["MercadoLivre:ClientSecret"] ?? "";
    private string RedirectUri =>
        config["MercadoLivre:RedirectUri"] ?? "https://httpbin.org/post";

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
        using var http = httpFactory.CreateClient("mercadolivre");
        using var content = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = ClientId,
                ["client_secret"] = ClientSecret,
            });
        using var response = await http.PostAsync(
            "https://api.mercadolibre.com/oauth/token", content, ct);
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
        using var http = httpFactory.CreateClient("mercadolivre");
        using var content = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["client_id"] = ClientId,
                ["client_secret"] = ClientSecret,
                ["code"] = code,
                ["redirect_uri"] = RedirectUri,
            });
        using var response = await http.PostAsync(
            "https://api.mercadolibre.com/oauth/token", content, ct);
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
        using var http = httpFactory.CreateClient("mercadolivre");
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await http.SendAsync(request, ct);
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

    public async Task<IReadOnlyList<CatalogSheetDto>> SearchCatalogSheetsAsync(
        string query, CancellationToken ct = default)
    {
        var url = "https://api.mercadolibre.com/products/search?site_id=MLB&limit=20&q="
            + Uri.EscapeDataString(query ?? "");
        using var json = await GetJsonAsync(url, ct);
        var sheets = new List<CatalogSheetDto>();
        if (json.RootElement.TryGetProperty("results", out var results))
            foreach (var item in results.EnumerateArray())
                sheets.Add(new CatalogSheetDto(
                    Str(item, "id"), Str(item, "name"), "", "novo", "", "",
                    Str(item, "domain_id"), true));
        return sheets;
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
        string mlQuestionId, string answerText, CancellationToken ct = default)
    {
        EnsureConfigured();
        var token = await GetAppTokenAsync(ct);
        using var http = httpFactory.CreateClient("mercadolivre");
        using var request = new HttpRequestMessage(
            HttpMethod.Post, "https://api.mercadolibre.com/answers");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var payload = JsonSerializer.Serialize(new
        {
            question_id = mlQuestionId,
            text = answerText,
        });
        request.Content = new StringContent(payload, Encoding.UTF8, "application/json");
        using var response = await http.SendAsync(request, ct);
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
