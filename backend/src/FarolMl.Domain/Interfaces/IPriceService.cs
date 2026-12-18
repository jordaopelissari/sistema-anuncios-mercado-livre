namespace FarolMl.Domain.Interfaces;

public interface IPriceService
{
    Task<LookupResponseDto> LookupByCodeAsync(string mode, string code, CancellationToken ct = default);
    Task<(int Added, int Assigned, int Total)> SeedPriceCatalogAsync(
        string companyId, CancellationToken ct = default);
    Task<PriceAnalysisResponseDto> GetPriceAnalysisAsync(
        string companyId, CancellationToken ct = default);
    Task<IReadOnlyList<PriceCorrectionResultDto>> ApplyPriceCorrectionsAsync(
        IReadOnlyList<PriceCorrectionDto> corrections, CancellationToken ct = default);

    Task<PriceQueuesResponseDto> GetPriceQueuesAsync(
        string companyId, CancellationToken ct = default);
}
