using FarolMl.Domain.Enums;

namespace FarolMl.Domain.Interfaces;

public interface IKeycloakProvisioningService
{
    Task<KeycloakProvisioningStatus> CreateUserAsync(
        string username, string email, string password, string role,
        Guid companyId, CancellationToken ct = default,
        string displayName = "", string[]? requiredActions = null);
    Task<KeycloakProvisioningStatus> CreateUserWithPasswordSetupEmailAsync(
        string username, string email, string role,
        Guid companyId, CancellationToken ct = default,
        string displayName = "", string[]? requiredActions = null);
    Task<bool> UpdatePasswordAsync(
        string username, string newPassword, CancellationToken ct = default,
        bool temporary = false);
    Task<bool> RevokeUserSessionsAsync(
        string username, CancellationToken ct = default);
    Task<bool> SetUserEnabledAsync(
        string username, bool enabled, CancellationToken ct = default);
    Task<bool> AddRequiredActionAsync(
        string username, string action, CancellationToken ct = default);
    Task<bool> SetSecondFactorAsync(
        string username, bool totpEnabled,
        CancellationToken ct = default);
}
