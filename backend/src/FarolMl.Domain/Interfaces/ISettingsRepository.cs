using System.Data;

namespace FarolMl.Domain.Interfaces;

public interface ISettingsRepository
{
    Task<SettingsDto?> GetAsync(CancellationToken ct = default);
    Task EnsureAsync(CancellationToken ct = default);
    Task UpdateAsync(SettingsDto settings, CancellationToken ct = default);
}
