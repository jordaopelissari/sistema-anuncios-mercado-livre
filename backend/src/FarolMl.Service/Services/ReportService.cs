using AutoMapper;
using FarolMl.Domain;
using Microsoft.Extensions.Configuration;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.Services;

public sealed class ReportService(
    IAdRepository ads,
    ISettingsRepository settings,
    IMapper mapper,
    ICacheService cache,
    IMlConnectionRepository connections,
    IMercadoLivreIntegrationService integration) : IReportService
{
    public async Task<DispatchTodayResponseDto> GetDispatchTodayAsync(
        Guid companyId, CancellationToken ct = default)
    {
        var zone = SaoPauloZone();
        var today = TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.UtcNow, zone).Date;
        var date = today.ToString("yyyy-MM-dd");
        if (integration.IsLocal)
            return new DispatchTodayResponseDto(
                [], 0, 0, 0, date, DateTime.UtcNow, true);
        var connection = await connections.GetConnectionAsync(companyId, ct);
        if (connection is not { Status: "connected" })
            throw new AppException(
                "Conecte a loja ao Mercado Livre para ver os produtos " +
                "para despachar hoje.",
                "ml_link_required", 403);
        return await cache.GetOrCreateAsync(
            CacheService.DispatchTodayKey(companyId, date),
            async () =>
            {
                var candidates = await integration.GetDispatchTodayAsync(
                    companyId, connection.MlUserId, ct);
                var items = candidates
                    .Where(item => item.HandlingDeadline is null
                        || TimeZoneInfo.ConvertTimeFromUtc(
                            DateTime.SpecifyKind(
                                item.HandlingDeadline.Value,
                                DateTimeKind.Utc),
                            zone).Date <= today)
                    .Select(item => item with
                    {
                        Overdue = item.HandlingDeadline is not null
                            && TimeZoneInfo.ConvertTimeFromUtc(
                                DateTime.SpecifyKind(
                                    item.HandlingDeadline.Value,
                                    DateTimeKind.Utc),
                                zone).Date < today,
                    })
                    .OrderBy(item => item.HandlingDeadline is null)
                    .ThenBy(item => item.HandlingDeadline)
                    .ThenBy(item => item.ProductTitle)
                    .ToList();
                return new DispatchTodayResponseDto(
                    items,
                    items.Select(item => item.OrderId).Distinct().Count(),
                    items.Sum(item => item.Quantity),
                    items.Sum(item => item.TotalAmount),
                    date,
                    DateTime.UtcNow,
                    false);
            },
            TimeSpan.FromMinutes(2),
            ct);
    }

    private static TimeZoneInfo SaoPauloZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(
                "America/Sao_Paulo");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.CreateCustomTimeZone(
                "America/Sao_Paulo", TimeSpan.FromHours(-3),
                "America/Sao_Paulo", "America/Sao_Paulo");
        }
    }

    public async Task<ReportResponseDto> GetReportAdsAsync(
        Guid companyId, string report, string sort,
        int offset, int limit, CancellationToken ct = default)
    {
        var (rows, total) = await ads.GetReportAsync(companyId, report, sort, offset, limit, ct);
        return new ReportResponseDto(mapper.Map<IReadOnlyList<AdResponseDto>>(rows), total);
    }

    public async Task<ReportResponseDto> GetRepublishQueueAsync(
        Guid companyId, string sort, int offset, int limit, CancellationToken ct = default)
    {
        var (rows, total) = await ads.GetRepublishQueueAsync(companyId, sort, offset, limit, ct);
        return new ReportResponseDto(mapper.Map<IReadOnlyList<AdResponseDto>>(rows), total);
    }

    public Task<long> GetRepublishCountAsync(Guid companyId, CancellationToken ct = default) =>
        cache.GetOrCreateAsync(
            CacheService.RepublishCountKey(companyId),
            () => ads.CountRepublishAsync(companyId, ct),
            TimeSpan.FromSeconds(60), ct);

    public async Task<RepublishResponseDto> RepublishAdsWithNewIdentityAsync(
        Guid companyId, IReadOnlyList<Guid> ids, CancellationToken ct = default)
    {
        if (ids.Count is < 1 or > 500)
            throw new AppException("Envie de 1 a 500 anúncios por vez.");
        var cfg = await settings.GetAsync(ct) ?? new SettingsDto { Id = SeedIds.SettingsId };
        var results = await ads.RepublishBatchAsync(
            companyId, ids, cfg.TemplateVersion, cfg.TemplateActive, DateTime.UtcNow, ct);
        await cache.InvalidateAsync(CacheService.RepublishCountKey(companyId), ct);
        return new RepublishResponseDto(
            mapper.Map<IReadOnlyList<RepublishItemDto>>(results),
            results.Count(r => r.Republished),
            cfg.TemplateVersion);
    }
}
