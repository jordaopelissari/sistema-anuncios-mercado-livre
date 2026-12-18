namespace FarolMl.Domain.Interfaces;

public interface IAdService
{
    Task<ListAdsResponseDto> ListAsync(
        string companyId, string stage, string search, string sort,
        int offset, int? limit, CancellationToken ct = default);
    Task<AdResponseDto> GetAsync(int id, CancellationToken ct = default);
    Task<int> CreateAsync(AdUpsertDto dto, CancellationToken ct = default);
    Task UpdateAsync(int id, AdUpsertDto dto, CancellationToken ct = default);
    Task ChangeStageAsync(int id, string stage, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
    Task<int> SeedExampleAsync(string companyId, CancellationToken ct = default);
    Task<(int Added, int Total)> SeedUnionCatalog300Async(CancellationToken ct = default);
}
