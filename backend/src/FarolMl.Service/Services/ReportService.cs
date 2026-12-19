using AutoMapper;
using FarolMl.Domain;
using Microsoft.Extensions.Configuration;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.Services;

public sealed class ReportService(
    IAdRepository ads,
    ISettingsRepository settings,
    IMapper mapper,
    ICacheService cache) : IReportService
{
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
