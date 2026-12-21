using System.Data;

namespace FarolMl.Domain.Interfaces;

public interface IAdRepository
{
    Task<AdDto?> GetAsync(Guid id, CancellationToken ct = default);
    Task<(IReadOnlyList<AdDto> Ads, AdCounts Counts)> ListAsync(
        Guid companyId, string stage, string search, string sort,
        int offset, int? limit, CancellationToken ct = default);
    Task<(IReadOnlyList<AdDto> Ads, long Total)> GetReportAsync(
        Guid companyId, string report, string sort,
        int offset, int limit, CancellationToken ct = default);
    Task<(IReadOnlyList<AdDto> Ads, long Total)> GetRepublishQueueAsync(
        Guid companyId, string sort, int offset, int limit,
        CancellationToken ct = default);
    Task<long> CountRepublishAsync(Guid companyId, CancellationToken ct = default);
    Task<IReadOnlyList<RepublishItem>> RepublishBatchAsync(
        Guid companyId, IReadOnlyList<Guid> ids, int version, bool active,
        DateTime now, CancellationToken ct = default);
    Task<IReadOnlyList<PriceAnalysisRow>> GetPriceAnalysisAsync(
        Guid companyId, CancellationToken ct = default);
    Task<Guid> CreateAsync(AdDto ad, CancellationToken ct = default);
    Task UpdateAsync(AdDto ad, CancellationToken ct = default);
    Task DeleteAsync(Guid id, Guid companyId, CancellationToken ct = default);
    Task SetMarketPriceAsync(Guid id, decimal marketPrice, CancellationToken ct = default);
    Task SetPriceAsync(Guid id, Guid companyId, decimal price, string mlSyncStatus,
        string mlSyncMessage, DateTime now, CancellationToken ct = default);
}
