namespace FarolMl.Domain.Interfaces;

public interface ISettingsService
{
    Task<SettingsResponseDto> GetAsync(string companyId, CancellationToken ct = default);
    Task<UpdateSettingsResponseDto> UpdateAsync(UpdateSettingsDto dto, CancellationToken ct = default);
}
