namespace FarolMl.Domain.Interfaces;

public interface IAdService
{
    Task<ListAdsResponseDto> ListAsync(
        Guid companyId, string stage, string search, string sort,
        int offset, int? limit, CancellationToken ct = default);
    Task<AdResponseDto> GetAsync(Guid id,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default);
    Task<Guid> CreateAsync(AdUpsertDto dto,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default);
    Task UpdateAsync(Guid id, AdUpsertDto dto,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default);
    Task ChangeStageAsync(Guid id, string stage,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default);
    Task DeleteAsync(Guid id,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default);
    Task<int> SeedExampleAsync(Guid companyId, CancellationToken ct = default);
    Task<(int Added, int Total)> SeedUnionCatalog300Async(Guid companyId, CancellationToken ct = default);
}
