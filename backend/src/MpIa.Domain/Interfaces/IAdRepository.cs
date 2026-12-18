using System.Data;

namespace MpIa.Domain.Interfaces;

public interface IAdRepository
{
    Task<Ad?> GetAsync(int id, CancellationToken ct = default);
    Task<(IReadOnlyList<Ad> Ads, AdCounts Counts)> ListAsync(
        string companyId, string stage, string search, string sort,
        int offset, int? limit, CancellationToken ct = default);
    Task<(IReadOnlyList<Ad> Ads, long Total)> GetReportAsync(
        string companyId, string report, string sort,
        int offset, int limit, CancellationToken ct = default);
    Task<(IReadOnlyList<Ad> Ads, long Total)> GetRepublishQueueAsync(
        string companyId, string sort, int offset, int limit,
        CancellationToken ct = default);
    Task<long> CountRepublishAsync(string companyId, CancellationToken ct = default);
    Task<IReadOnlyList<RepublishItem>> RepublishBatchAsync(
        string companyId, IReadOnlyList<int> ids, int version, bool active,
        DateTime now, CancellationToken ct = default);
    Task<IReadOnlyList<PriceAnalysisRow>> GetPriceAnalysisAsync(
        string companyId, CancellationToken ct = default);
    Task<int> CreateAsync(Ad ad, CancellationToken ct = default);
    Task UpdateAsync(Ad ad, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
    Task SetMarketPriceAsync(int id, decimal marketPrice, CancellationToken ct = default);
    Task SetPriceAsync(int id, decimal price, string mlSyncStatus,
        string mlSyncMessage, DateTime now, CancellationToken ct = default);
}
