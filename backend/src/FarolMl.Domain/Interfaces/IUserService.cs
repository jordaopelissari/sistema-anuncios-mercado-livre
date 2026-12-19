namespace FarolMl.Domain.Interfaces;

public interface IUserService
{
    Task<UserPermissionsResponseDto> ListPermissionsAsync(
        Guid companyId, CancellationToken ct = default);
    Task<(string Username, string GeneratedPassword, bool KeycloakProvisioned)> CreateUserAsync(
        Guid companyId, string username, string email, string connectionMethod, CancellationToken ct = default);
    Task UpdatePermissionsAsync(
        Guid companyId, string username, UpdatePermissionsDto dto, CancellationToken ct = default);
    Task<Guid> CreateRequestAsync(
        Guid companyId, string username, string kind, string newUsername,
        CancellationToken ct = default);
    Task<IReadOnlyList<CredentialRequestResponseDto>> ListRequestsAsync(CancellationToken ct = default);
    Task<string> ResolveRequestAsync(Guid id, bool approve, CancellationToken ct = default);
}
