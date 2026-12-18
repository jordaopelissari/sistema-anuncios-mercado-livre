using System.Data;

namespace MpIa.Domain.Interfaces;

public interface ISettingsRepository
{
    Task<Settings?> GetAsync(CancellationToken ct = default);
    Task EnsureAsync(CancellationToken ct = default);
    Task UpdateAsync(Settings settings, CancellationToken ct = default);
}
