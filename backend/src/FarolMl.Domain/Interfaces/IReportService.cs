namespace FarolMl.Domain.Interfaces;

public interface IReportService
{
    Task<ReportResponseDto> GetReportAdsAsync(
        string companyId, string report, string sort,
        int offset, int limit, CancellationToken ct = default);
    Task<ReportResponseDto> GetRepublishQueueAsync(
        string companyId, string sort, int offset, int limit, CancellationToken ct = default);
    Task<long> GetRepublishCountAsync(string companyId, CancellationToken ct = default);
    Task<RepublishResponseDto> RepublishAdsWithNewIdentityAsync(
        string companyId, IReadOnlyList<int> ids, CancellationToken ct = default);
}
