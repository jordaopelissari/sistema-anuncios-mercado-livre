using AutoMapper;
using MpIa.Domain;
using Microsoft.Extensions.Configuration;

namespace MpIa.Service;

/// <summary>Lookup by code, price catalog and price analysis.</summary>
public sealed class PriceService(
    IAdRepository ads,
    ICatalogRepository catalog,
    IMercadoLibreService ml,
    IMercadoLivreRepository mlData,
    IMercadoLivreIntegrationService integration,
    IMercadoLivreSyncService sync,
    IMercadoLivreConnectionService connection,
    IMapper mapper) : IPriceService
{
    /// <summary>"In agreement" price band: ±12% of the market price.</summary>
    private const decimal BandPercent = 12m;

    // ── lookupByCode: simple lookup by SKU or barcode ───────────────────────
    // No photo analysis: the lookup base returns the data and the photo
    // only fills the ad.
    public async Task<LookupResponseDto> LookupByCodeAsync(
        string mode, string code, CancellationToken ct = default)
    {
        var item = await catalog.SearchAsync(mode, code.Trim(), ct);
        if (item is null) return new LookupResponseDto(false, null);
        return new LookupResponseDto(true, mapper.Map<CatalogProductDto>(item));
    }

    // ── seedPriceCatalog: guarantees a market price for the analysis ────────
    public async Task<(int Added, int Assigned, int Total)> SeedPriceCatalogAsync(
        string companyId, CancellationToken ct = default)
    {
        // Simulated market prices are demo data: local mode only.
        if (!integration.IsLocal) return (0, 0, 0);
        var rows = await ads.GetPriceAnalysisAsync(companyId, ct);
        var assigned = 0;
        foreach (var row in rows.Where(r => r.MarketPrice is null))
        {
            var (market, _) = await ml.ComparePriceAsync(row.Id, row.Price, null);
            await ads.SetMarketPriceAsync(row.Id, market, ct);
            assigned++;
        }
        return (0, assigned, rows.Count);
    }

    // ── getPriceAnalysis ─────────────────────────────────────────────────────
    public async Task<PriceAnalysisResponseDto> GetPriceAnalysisAsync(
        string companyId, CancellationToken ct = default)
    {
        var rows = await ads.GetPriceAnalysisAsync(companyId, ct);
        var items = new List<PriceAnalysisItemDto>();
        int ok = 0, above = 0, below = 0;
        foreach (var row in rows)
        {
            var price = row.Price;
            // Real mode has no competitor median (403 policy): the
            // reference is the saved market price, or the ad's own
            // price when none was saved — never an invented median.
            var (market, comparables) = integration.IsLocal
                ? await ml.ComparePriceAsync(row.Id, price, row.MarketPrice)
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

    // ── getPriceQueues: catalog dispute + own-ad review ────────────────────
    // No competitor median exists in the real API: catalog ads are
    // diagnosed by the buy-box dispute (price_to_win) and used/standalone
    // ads by their own metrics. Diagnostics come from the sync job; the
    // first read syncs once so the screen never opens empty.
    public async Task<PriceQueuesResponseDto> GetPriceQueuesAsync(
        string companyId, CancellationToken ct = default)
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

    // ── applyPriceCorrections: at most 50 at a time (the screen sends up to 5)
    public async Task<IReadOnlyList<PriceCorrectionResultDto>> ApplyPriceCorrectionsAsync(
        IReadOnlyList<PriceCorrectionDto> corrections, CancellationToken ct = default)
    {
        if (corrections.Count is < 1 or > 50)
            throw new AppException("Envie de 1 a 50 correções por vez.");
        var results = new List<PriceCorrectionResultDto>();
        foreach (var correction in corrections)
        {
            var ad = await ads.GetAsync(correction.Id, ct);
            if (ad is null) continue;
            if (correction.Price <= 0)
                throw new AppException(
                    "Informe um preço maior que zero para publicar.");
            // Real mode + connected store updates the listing on ML;
            // local mode keeps the simulation.
            PublishResult pub;
            if (integration.IsLocal)
                pub = await ml.PublishAsync(ad.Title, correction.Price);
            else if (await connection.IsConnectedAsync(ad.CompanyId, ct))
            {
                ad.Price = correction.Price;
                pub = await integration.PublishAdAsync(ad, ct);
            }
            else
                throw new AppException(
                    "Loja não conectada ao Mercado Livre: conecte pela " +
                    "tela de conexão antes de corrigir preços.");
            await ads.SetPriceAsync(
                correction.Id, correction.Price,
                pub.Updated ? "sincronizado" : "falhou",
                pub.Message, DateTime.UtcNow, ct);
            results.Add(new PriceCorrectionResultDto(correction.Id, pub.Updated, pub.Message));
        }
        return results;
    }
}

/// <summary>Paginated reports and bulk republish.</summary>
public sealed class ReportService(
    IAdRepository ads,
    ISettingsRepository settings,
    IMapper mapper,
    CacheService cache) : IReportService
{
    public async Task<ReportResponseDto> GetReportAdsAsync(
        string companyId, string report, string sort,
        int offset, int limit, CancellationToken ct = default)
    {
        var (rows, total) = await ads.GetReportAsync(companyId, report, sort, offset, limit, ct);
        return new ReportResponseDto(mapper.Map<IReadOnlyList<AdDto>>(rows), total);
    }

    public async Task<ReportResponseDto> GetRepublishQueueAsync(
        string companyId, string sort, int offset, int limit, CancellationToken ct = default)
    {
        var (rows, total) = await ads.GetRepublishQueueAsync(companyId, sort, offset, limit, ct);
        return new ReportResponseDto(mapper.Map<IReadOnlyList<AdDto>>(rows), total);
    }

    public Task<long> GetRepublishCountAsync(string companyId, CancellationToken ct = default) =>
        cache.GetOrCreateAsync(
            CacheService.RepublishCountKey(companyId),
            () => ads.CountRepublishAsync(companyId, ct),
            TimeSpan.FromSeconds(60), ct);

    /// <summary>
    /// Bulk republish with the new visual identity: the company's published
    /// ads the user selected in the queue are re-stamped with the CURRENT
    /// identity state (version + toggle) and the republish is RECORDED on
    /// each ad (template_republished_at). Republishing on Mercado Livre
    /// itself is simulated in the MVP. Ads that are not stale — or do not
    /// belong to the company — are skipped and reported one by one.
    /// </summary>
    public async Task<RepublishResponseDto> RepublishAdsWithNewIdentityAsync(
        string companyId, IReadOnlyList<int> ids, CancellationToken ct = default)
    {
        if (ids.Count is < 1 or > 500)
            throw new AppException("Envie de 1 a 500 anúncios por vez.");
        var cfg = await settings.GetAsync(ct) ?? new Settings { Id = 1 };
        var results = await ads.RepublishBatchAsync(
            companyId, ids, cfg.TemplateVersion, cfg.TemplateActive, DateTime.UtcNow, ct);
        await cache.InvalidateAsync(CacheService.RepublishCountKey(companyId), ct);
        return new RepublishResponseDto(
            mapper.Map<IReadOnlyList<RepublishItemDto>>(results),
            results.Count(r => r.Republished),
            cfg.TemplateVersion);
    }
}

/// <summary>Platform status (integration screen) and counts.</summary>
public sealed class SystemService(
    ISystemRepository system,
    IMapper mapper,
    IConfiguration config,
    CacheService cache) : ISystemService
{
    public IntegrationDto GetIntegration() => new(
        config["Api:BaseUrl"] ?? "http://localhost:5080",
        (config["Keycloak:Url"] ?? "http://localhost:8080") + "/realms/" + (config["Keycloak:Realm"] ?? "MP-IA"),
        cache.IsRedisActive,
        "real");

    public async Task<StatusResponseDto> GetStatusAsync(CancellationToken ct = default)
    {
        StatusStepDto step(string key, string label, string status, string detail) =>
            new(key, label, status, detail);
        var counts = await system.GetCountsAsync(ct);
        return new StatusResponseDto("real",
        [
            step("banco", "PostgreSQL conectado", "ok",
                $"Dapper + stored procedures — {counts.Ads} anúncios, {counts.Companies} lojas."),
            step("auth", "Autenticação", "ok",
                "Bearer JWT do Keycloak (realm MP-IA); a página de login é a do Keycloak, com redefinição de senha por e-mail."),
            step("antiforgery", "Antiforgery", "ok",
                "Token real em GET /antiforgery/token (cookie + header X-XSRF-TOKEN), validado em toda escrita."),
            step("cache", "Cache", cache.IsRedisActive ? "ok" : "pulado",
                cache.IsRedisActive
                    ? "Redis conectado — configurações, lojas e contagens cacheadas (pronto para Kubernetes)."
                    : "Redis não configurado — cache em memória do processo."),
            step("mercado_livre", "Mercado Livre",
                config.GetValue("MercadoLivre:UseLocalIntegration", true) ? "mock" : "ok",
                config.GetValue("MercadoLivre:UseLocalIntegration", true)
                    ? "Integração local/mock ativa (MercadoLivre:UseLocalIntegration=true): catálogo, disputa de preço e perguntas vêm do backend, sem chamada ao Mercado Livre."
                    : "Integração real com a API do Mercado Livre (UseLocalIntegration=false)."),
            step("ia", "IA de catalogação", "mock",
                "Identificação simulada pela base de consulta (ICatalogAiService)."),
        ]);
    }

    public async Task<CountsDto> GetCountsAsync(CancellationToken ct = default)
    {
        var counts = await system.GetCountsAsync(ct);
        return mapper.Map<CountsDto>(counts);
    }

    public async Task<(int Companies, int Users, int Ads)> SeedPlatformAsync(CancellationToken ct = default)
    {
        // The platform is seeded by seed.sql when the database comes up
        // (empty database) — this operation only returns the current counts.
        var counts = await system.GetCountsAsync(ct);
        return ((int)counts.Companies, (int)counts.Users, (int)counts.Ads);
    }
}
