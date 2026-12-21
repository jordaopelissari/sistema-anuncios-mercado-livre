namespace FarolMl.Domain.Interfaces;

public interface ISettingsService
{
    Task<SettingsResponseDto> GetAsync(Guid companyId, CancellationToken ct = default);
    Task<UpdateSettingsResponseDto> UpdateAsync(
        UpdateSettingsDto dto, bool isPlatformAdmin, string username,
        CancellationToken ct = default);
}
