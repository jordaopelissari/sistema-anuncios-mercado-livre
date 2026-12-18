namespace FarolMl.Domain.Interfaces;

public interface IKeycloakProvisioningService
{
    Task<bool> CreateUserAsync(
        string username, string email, string password, string role,
        string companyId, CancellationToken ct = default,
        string displayName = "", string[]? requiredActions = null);
    Task<bool> UpdatePasswordAsync(
        string username, string newPassword, CancellationToken ct = default);
}
