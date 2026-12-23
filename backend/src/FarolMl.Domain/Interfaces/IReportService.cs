namespace FarolMl.Domain.Interfaces;

public interface IReportService
{
    Task<DispatchTodayResponseDto> GetDispatchTodayAsync(
        Guid companyId, CancellationToken ct = default);
    Task<SalesStatusResponseDto> GetSalesStatusAsync(
        Guid companyId, int periodDays, CancellationToken ct = default);
    Task<ReportResponseDto> GetReportAdsAsync(
        Guid companyId, string report, string sort,
        int offset, int limit, CancellationToken ct = default);
    Task<ReportResponseDto> GetRepublishQueueAsync(
        Guid companyId, string sort, int offset, int limit, CancellationToken ct = default);
    Task<long> GetRepublishCountAsync(Guid companyId, CancellationToken ct = default);
    Task<RepublishResponseDto> RepublishAdsWithNewIdentityAsync(
        Guid companyId, IReadOnlyList<Guid> ids, CancellationToken ct = default);
}
