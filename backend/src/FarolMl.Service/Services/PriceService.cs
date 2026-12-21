using AutoMapper;
using FarolMl.Domain;
using Microsoft.Extensions.Configuration;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.Services;

public sealed class PriceService(
    IAdRepository ads,
    ICatalogRepository catalog,
    IMercadoLivreRepository mlData,
    IMercadoLivreIntegrationService integration,
    IMercadoLivreSyncService sync,
    IMercadoLivreConnectionService connection,
    IMercadoLivreOutboxService outbox,
    IMapper mapper) : IPriceService
{

    private const decimal BandPercent = 12m;

    public async Task<LookupResponseDto> LookupByCodeAsync(
        string mode, string code, CancellationToken ct = default)
    {
        var item = await catalog.SearchAsync(mode, code.Trim(), ct);
        if (item is null) return new LookupResponseDto(false, null);
        return new LookupResponseDto(true, mapper.Map<CatalogProductDto>(item));
    }

    public async Task<(int Added, int Assigned, int Total)> SeedPriceCatalogAsync(
        Guid companyId, CancellationToken ct = default)
    {

        if (!integration.IsLocal) return (0, 0, 0);
        var rows = await ads.GetPriceAnalysisAsync(companyId, ct);
        var assigned = 0;
        foreach (var row in rows.Where(r => r.MarketPrice is null))
        {
            var (market, _) = await integration.ComparePriceAsync(row.Id, row.Price, null, ct);
            await ads.SetMarketPriceAsync(row.Id, market, ct);
            assigned++;
        }
        return (0, assigned, rows.Count);
    }

    public async Task<PriceAnalysisResponseDto> GetPriceAnalysisAsync(
        Guid companyId, CancellationToken ct = default)
    {
        var rows = await ads.GetPriceAnalysisAsync(companyId, ct);
        var items = new List<PriceAnalysisItemDto>();
        int ok = 0, above = 0, below = 0;
        foreach (var row in rows)
        {
            var price = row.Price;

            var (market, comparables) = integration.IsLocal
                ? await integration.ComparePriceAsync(row.Id, price, row.MarketPrice, ct)
                : (row.MarketPrice ?? price, 0);
            var min = Math.Round(market * (1 - BandPercent / 100m), 2);
            var max = Math.Round(market * (1 + BandPercent / 100m), 2);
            var status = price > max ? "acima" : price < min ? "abaixo" : "ok";
            if (status == "ok") ok++; else if (status == "acima") above++; else below++;
            var deviation = market == 0 ? 0m : Math.Round((price - market) / market * 100m, 1);
            items.Add(new PriceAnalysisItemDto(
                row.Id, row.Title, row.PhotoKey, row.MlId,
                row.Stage == "publicado",
                price, market, min, max, comparables, deviation, status,
                row.MlSyncStatus, row.MlSyncMessage));
        }
        return new PriceAnalysisResponseDto(items, new PriceAnalysisSummaryDto(
            rows.Count, above + below, above, below, ok, rows.Count));
    }

    public async Task<PriceQueuesResponseDto> GetPriceQueuesAsync(
        Guid companyId, CancellationToken ct = default)
    {
        var diagnostics = await mlData.ListPriceDiagnosticsAsync(companyId, ct);
        if (diagnostics.Count == 0)
        {
            await sync.SyncCompanyAsync(companyId, ct);
            diagnostics = await mlData.ListPriceDiagnosticsAsync(companyId, ct);
        }
        var rows = await ads.GetPriceAnalysisAsync(companyId, ct);
        var readings = await mlData.ListLatestCompetitionAsync(companyId, ct);
        var readingByAd = readings.ToDictionary(r => r.AdId);
        var diagnosticByAd = diagnostics.ToDictionary(d => d.AdId);
        var questionsByAd = await mlData.CountQuestionsByCompanyAsync(companyId, ct);

        var catalogQueue = new List<PriceQueueItemDto>();
        var reviewQueue = new List<PriceQueueItemDto>();
        foreach (var row in rows.Where(r => r.Stage is "publicado" or "pausado"))
        {
            diagnosticByAd.TryGetValue(row.Id, out var diagnostic);
            var kind = diagnostic?.Kind
                ?? (row.CatalogListing ? "catalog" : "review");
            CompetitionDto? competition = null;
            if (readingByAd.TryGetValue(row.Id, out var reading))
                competition = new CompetitionDto(
                    reading.AdId, reading.CatalogProductId, reading.Status,
                    reading.PriceToWin, reading.CurrentPrice,
                    reading.VisitShare,
                    reading.CompetitorsSharingFirstPlace,
                    reading.Boosts.Length == 0
                        ? [] : reading.Boosts.Split(','),
                    reading.WinnerSeller, reading.WinnerPrice, reading.ReadAt);
            var days = Math.Max(0,
                (DateTime.UtcNow - (row.PublishedAt ?? row.CreatedAt)).Days);
            var questions = questionsByAd.GetValueOrDefault(row.Id);
            var item = new PriceQueueItemDto(
                row.Id, row.Title, row.PhotoKey, row.MlId, row.Condition,
                row.CatalogListing, row.Price,
                diagnostic?.Severity ?? "ok",
                diagnostic?.Reason ?? "Aguardando a primeira sincronização.",
                diagnostic?.SuggestedPrice, competition,
                days, row.Visits, questions, row.SalesCount);
            if (kind == "catalog") catalogQueue.Add(item);
            else reviewQueue.Add(item);
        }
        static int SeverityRank(PriceQueueItemDto item) => item.Severity switch
        {
            "high" => 0,
            "attention" => 1,
            _ => 2,
        };
        return new PriceQueuesResponseDto(
            catalogQueue.OrderBy(SeverityRank).ThenBy(i => i.Title).ToList(),
            reviewQueue.OrderBy(SeverityRank).ThenBy(i => i.Title).ToList(),
            integration.IsLocal);
    }

    public async Task<IReadOnlyList<PriceCorrectionResultDto>> ApplyPriceCorrectionsAsync(
        IReadOnlyList<PriceCorrectionDto> corrections,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default)
    {
        if (corrections.Count is < 1 or > 50)
            throw new AppException("Envie de 1 a 50 correções por vez.");
        var validated = new List<(PriceCorrectionDto Correction, AdDto Ad)>();
        foreach (var correction in corrections)
        {
            if (correction.Price <= 0)
                throw new AppException(
                    "Informe um preço maior que zero para publicar.");
            var ad = await ads.GetAsync(correction.Id, ct);
            if (ad is null
                || (allowedStoreIds is not null
                    && !allowedStoreIds.Contains(ad.CompanyId)))
                throw new AppException(
                    "Anúncio não encontrado.", "not_found", 404);
            if (!integration.IsLocal
                && !await connection.IsConnectedAsync(ad.CompanyId, ct))
                throw new AppException(
                    "Loja não conectada ao Mercado Livre: conecte pela " +
                    "tela de conexão antes de corrigir preços.");
            validated.Add((correction, ad));
        }
        var results = new List<PriceCorrectionResultDto>();
        foreach (var (correction, ad) in validated)
        {
            ad.Price = correction.Price;
            ad.UpdatedAt = DateTime.UtcNow;
            await outbox.EnqueueUpdateAdPriceAsync(
                ad, correction.Price, ct);
            var message =
                "Correção registrada e aguardando sincronização.";
            await ads.SetPriceAsync(
                correction.Id, ad.CompanyId, correction.Price,
                "pendente", message, DateTime.UtcNow, ct);
            results.Add(new PriceCorrectionResultDto(
                correction.Id, true, message));
        }
        return results;
    }
}
