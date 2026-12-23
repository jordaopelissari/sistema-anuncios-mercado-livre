using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.ExternalServices.MercadoLivre;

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

public sealed class LocalMercadoLivreIntegrationService
    : IMercadoLivreIntegrationService
{
    public bool IsLocal => true;

    private static readonly CatalogSheetDto[] Sheets = BuildSheets();

    private static CatalogSheetDto[] BuildSheets()
    {
        var sheets = new List<CatalogSheetDto>
        {
            new("MLB-CATALOG-MONROE-ONIX",
                "Amortecedor Traseiro Monroe Onix / Prisma 2013 a 2019",
                SeedIds.Photo("amortecedor"), "novo", "MONROE-ONIX-TR", "",
                "Marca: Monroe · Posição: traseiro · Tipo: a gás", true),
            new("MLB-CATALOG-MONROE-DIREITO",
                "Amortecedor Dianteiro Direito Monroe Gol / Voyage G5 a G8",
                SeedIds.Photo("amortecedor-diant"), "novo", "MONROE-GOL-DD", "",
                "Marca: Monroe · Posição: dianteiro direito · Tipo: a gás", true),
            new("MLB-CATALOG-MONROE-ESQUERDO",
                "Amortecedor Dianteiro Esquerdo Monroe Gol / Voyage G5 a G8",
                SeedIds.Photo("amortecedor-diant"), "novo", "MONROE-GOL-DE", "",
                "Marca: Monroe · Posição: dianteiro esquerdo · Tipo: a gás", true),
            new("MLB-CATALOG-BATERIA-BOSCH-60",
                "Bateria Bosch S6X 60D 12V 60Ah Livre de Manutenção",
                SeedIds.Photo("bateria"), "novo", "BOSCH-S6X-60D", "",
                "Marca: Bosch · Capacidade: 60Ah · Tensão: 12V", true),
            new("MLB-CATALOG-PASTILHA-FREIO",
                "Pastilha de Freio Dianteira — jogo com 4 peças",
                SeedIds.Photo("pastilha"), "novo", "PST-FRT-JG4", "",
                "Posição: dianteira · Jogo com 4 peças", true),
            new("MLB-CATALOG-BOMBA-UNIVERSAL",
                "Bomba de Combustível Elétrica Universal 3 Bar",
                SeedIds.Photo("bomba"), "novo", "BMB-UNV-3BAR", "",
                "Pressão: 3 bar · Universal flex", true),
            new("MLB-CATALOG-FILTRO-OLEO",
                "Filtro de Óleo Fram PH4967 — linha leve",
                null, "novo", "FRAM-PH4967", "",
                "Marca: Fram · Rosca: 3/4-16", true),
            new("MLB-CATALOG-KIT-EMBREAGEM-LUK",
                "Kit Embreagem Luk Palio / Siena 1.0 Fire",
                SeedIds.Photo("embreagem"), "novo", "LUK-PALIO-FIRE", "",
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
                title, SeedIds.Photo(photoKey), "novo", partNumber, "", attributes, true));

        string Part(string brand, string category) =>
            $"{CatalogSheetSearchRules.Slug(brand).ToUpperInvariant()}-" +
            $"{category}-{sheets.Count + 1:000}";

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

        foreach (var brand in new[] { "Fras-le", "Cobreq", "TRW" })
        foreach (var app in new[] { onix, gol, hb20, corolla })
            Add(
                $"Pastilha de Freio Dianteira {brand} {app.Name} {app.Years} — jogo com 4 peças",
                "pastilha", Part(brand, "PST"),
                $"Marca: {brand} · Posição: dianteira · Aplicação: {app.Name} · Anos: {app.Years}");

        foreach (var kind in new[] { "Óleo", "Ar do Motor", "Combustível" })
        foreach (var brand in new[] { "Fram", "Mann" })
        foreach (var app in new[] { onix, gol })
            Add(
                $"Filtro de {kind} {brand} {app.Name} {app.Years}",
                "", Part(brand, "FLT"),
                $"Marca: {brand} · Tipo: {kind.ToLowerInvariant()} · Aplicação: {app.Name} · Anos: {app.Years}");

        foreach (var brand in new[] { "NGK", "Bosch" })
        foreach (var app in new[] { onix, gol, hb20, corolla })
            Add(
                $"Vela de Ignição {brand} {app.Name} {app.Years} — jogo com 4 peças",
                "", Part(brand, "VEL"),
                $"Marca: {brand} · Aplicação: {app.Name} · Anos: {app.Years} · Jogo com 4 peças");

        foreach (var brand in new[] { "Gates", "Dayco", "Continental" })
        foreach (var app in new[] { onix, gol, palio })
            Add(
                $"Kit Correia Dentada {brand} {app.Name} {app.Years}",
                "correia", Part(brand, "COR"),
                $"Marca: {brand} · Aplicação: {app.Name} · Anos: {app.Years} · Com tensionador");

        foreach (var brand in new[] { "SKF", "NSK", "FAG" })
        foreach (var app in new[] { onix, gol, hb20 })
            Add(
                $"Rolamento de Roda Dianteiro {brand} {app.Name} {app.Years}",
                "", Part(brand, "ROL"),
                $"Marca: {brand} · Posição: dianteiro · Aplicação: {app.Name} · Anos: {app.Years}");

        foreach (var brand in new[] { "Bosch", "Delphi", "Magneti Marelli" })
        foreach (var app in new[] { onix, gol, hb20 })
            Add(
                $"Sensor de Oxigênio {brand} {app.Name} {app.Years}",
                "", Part(brand, "SEN"),
                $"Marca: {brand} · Aplicação: {app.Name} · Anos: {app.Years} · Flex");

        foreach (var side in new[] { "Direito", "Esquerdo" })
        foreach (var brand in new[] { "Arteb", "TYC" })
        foreach (var app in new[] { onix, gol })
            Add(
                $"Farol Principal {side} {brand} {app.Name} {app.Years} — novo",
                "farol", Part(brand, "FAR"),
                $"Marca: {brand} · Lado: {side.ToLowerInvariant()} · Aplicação: {app.Name} · Anos: {app.Years}");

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
        Guid companyId, string query, int offset, int limit,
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

        var visits = ad.Visits + 3 + Math.Abs(ad.Id.GetHashCode()) % 7;
        var sales = ad.SalesCount + (ad.SalesCount > 0 && Math.Abs(ad.Id.GetHashCode()) % 3 == 0 ? 1 : 0);
        return Task.FromResult((visits, sales));
    }

    public Task<IReadOnlyList<QuestionRow>> FetchQuestionsAsync(
        Guid companyId, IReadOnlyList<SyncAdRow> ads,
        CancellationToken ct = default) =>

        Task.FromResult<IReadOnlyList<QuestionRow>>([]);

    public Task AnswerQuestionAsync(
        Guid companyId, string mlQuestionId, string answerText,
        CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task<decimal?> GetPriceSuggestionAsync(
        SyncAdRow ad, CancellationToken ct = default)
    {

        if (!ad.CatalogListing && Math.Abs(ad.Id.GetHashCode()) % 3 == 0)
            return Task.FromResult<decimal?>(null);
        return Task.FromResult<decimal?>(Math.Round(ad.Price * 0.9m, 2));
    }

    public Task<PublishResult> PublishAdAsync(
        AdDto ad, CancellationToken ct = default) =>
        Task.FromResult(new PublishResult(true,
            ad.MlId.Length > 0 ? ad.MlId
                : "MLB" + (1000000000 + Math.Abs(ad.Title.GetHashCode()) % 899999999),
            "Mercado Livre: publicação atualizada (integração local — sem chamada real)."));

    public Task<PublishResult> PauseAdAsync(
        Guid companyId, string mlId, CancellationToken ct = default) =>
        Task.FromResult(new PublishResult(true, mlId,
            "Mercado Livre: anúncio pausado (integração local — sem chamada real)."));

    public Task<(decimal, int)> ComparePriceAsync(
        Guid adId, decimal currentPrice, decimal? savedMarketPrice,
        CancellationToken ct = default)
    {
        var market = savedMarketPrice ?? Math.Round(currentPrice * 1.03m, 2);
        return Task.FromResult((market, 5 + Math.Abs(adId.GetHashCode()) % 12));
    }

    public Task<IReadOnlyList<string>> ListSellerItemIdsAsync(
        Guid companyId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<string>>([]);

    public Task<IReadOnlyList<MlItemSnapshot>> GetItemsAsync(
        Guid companyId, IReadOnlyList<string> mlIds,
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<MlItemSnapshot>>([]);

    public Task<MlItemSnapshot?> GetItemAsync(
        Guid companyId, string mlId, CancellationToken ct = default) =>
        Task.FromResult<MlItemSnapshot?>(null);

    public Task<MlQuestionSnapshot?> GetQuestionAsync(
        Guid companyId, string mlQuestionId,
        CancellationToken ct = default) =>
        Task.FromResult<MlQuestionSnapshot?>(null);

    public Task<IReadOnlyList<DispatchTodayItemDto>> GetDispatchTodayAsync(
        Guid companyId, long mlUserId,
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<DispatchTodayItemDto>>([]);

    public Task<IReadOnlyList<PostSaleOrderSnapshot>>
        GetRecentOrdersForPostSaleAsync(
            Guid companyId, long mlUserId,
            CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PostSaleOrderSnapshot>>([]);

    public Task<IReadOnlyList<PostSaleUnreadSnapshot>>
        GetUnreadPostSaleAsync(
            Guid companyId, long sellerId,
            CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PostSaleUnreadSnapshot>>([]);

    public Task<IReadOnlyList<PostSaleMessageSnapshot>>
        GetPostSaleMessagesAsync(
            Guid companyId, string packId, long sellerId,
            CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PostSaleMessageSnapshot>>([]);

    public Task<PostSaleMessageSnapshot?> GetPostSaleMessageAsync(
        Guid companyId, string mlMessageId,
        CancellationToken ct = default) =>
        Task.FromResult<PostSaleMessageSnapshot?>(null);

    public Task<PostSaleMessageSnapshot> SendPostSaleMessageAsync(
        Guid companyId, string packId, long sellerId,
        long recipientUserId, string text,
        CancellationToken ct = default) =>
        throw new AppException(
            "Integração local/mock ativa: a mensagem pós-venda não " +
            "foi enviada ao Mercado Livre. Defina " +
            "MERCADOLIVRE_USE_LOCAL=false na API e no Worker.");
    public Task<SalesStatusFetchDto> GetSalesStatusAsync(
        Guid companyId, long mlUserId, int periodDays,
        CancellationToken ct = default) =>
        Task.FromResult(new SalesStatusFetchDto([], 0, false));
}
