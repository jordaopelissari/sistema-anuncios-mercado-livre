namespace FarolMl.Domain.Interfaces;

public interface IPriceService
{
    Task<LookupResponseDto> LookupByCodeAsync(string mode, string code, CancellationToken ct = default);
    Task<(int Added, int Assigned, int Total)> SeedPriceCatalogAsync(
        Guid companyId, CancellationToken ct = default);
    Task<PriceAnalysisResponseDto> GetPriceAnalysisAsync(
        Guid companyId, CancellationToken ct = default);
    Task<IReadOnlyList<PriceCorrectionResultDto>> ApplyPriceCorrectionsAsync(
        IReadOnlyList<PriceCorrectionDto> corrections,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default);

    Task<PriceQueuesResponseDto> GetPriceQueuesAsync(
        Guid companyId, CancellationToken ct = default);
}
