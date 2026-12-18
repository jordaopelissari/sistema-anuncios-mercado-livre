namespace FarolMl.Domain.Interfaces;

public interface IUserService
{
    Task<UserPermissionsResponseDto> ListPermissionsAsync(
        string companyId, CancellationToken ct = default);
    Task<(string Username, string GeneratedPassword, bool KeycloakProvisioned)> CreateUserAsync(
        string companyId, string username, string email, CancellationToken ct = default);
    Task UpdatePermissionsAsync(
        string companyId, string username, UpdatePermissionsDto dto, CancellationToken ct = default);
    Task<int> CreateRequestAsync(
        string companyId, string username, string kind, string newUsername,
        CancellationToken ct = default);
    Task<IReadOnlyList<CredentialRequestResponseDto>> ListRequestsAsync(CancellationToken ct = default);
    Task<string> ResolveRequestAsync(int id, bool approve, CancellationToken ct = default);
}
