namespace FarolMl.Domain.Interfaces;

public interface IUserPreferenceService
{
    Task<string> GetAsync(
        string companyId, string username, string key,
        CancellationToken ct = default);
    Task SetAsync(
        string companyId, string username, string key, string value,
        CancellationToken ct = default);
}
