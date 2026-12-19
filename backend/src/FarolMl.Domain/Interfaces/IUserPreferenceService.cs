namespace FarolMl.Domain.Interfaces;

public interface IUserPreferenceService
{
    Task<string> GetAsync(
        Guid companyId, string username, string key,
        CancellationToken ct = default);
    Task SetAsync(
        Guid companyId, string username, string key, string value,
        CancellationToken ct = default);
}
