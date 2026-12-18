namespace MpIa.Domain.Interfaces;

public interface ISettingsService
{
    Task<SettingsDto> GetAsync(string companyId, CancellationToken ct = default);
    Task<UpdateSettingsResponseDto> UpdateAsync(UpdateSettingsDto dto, CancellationToken ct = default);
}
