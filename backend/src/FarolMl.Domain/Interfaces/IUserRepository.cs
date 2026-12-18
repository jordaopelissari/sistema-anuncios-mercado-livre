using System.Data;

namespace FarolMl.Domain.Interfaces;

public interface IUserRepository
{
    Task<IReadOnlyList<UserPermissionDto>> ListPermissionsAsync(
        string companyId, CancellationToken ct = default);
    Task SavePermissionAsync(UserPermissionDto permission, CancellationToken ct = default);
    Task CascadeSuperUserAsync(string companyId, string username, CancellationToken ct = default);
    Task SaveConnectionAsync(string companyId, string username,
        string connectionMethod, string secondFactor,
        CancellationToken ct = default);
    Task<CredentialDto?> GetCredentialAsync(string username, CancellationToken ct = default);
    Task SaveCredentialAsync(CredentialDto credential, CancellationToken ct = default);
    Task RenameCredentialAsync(string oldUsername, string newUsername, CancellationToken ct = default);
    Task<IReadOnlyList<CredentialRequestDto>> ListRequestsAsync(CancellationToken ct = default);
    Task<int> CreateRequestAsync(CredentialRequestDto request, CancellationToken ct = default);
    Task ResolveRequestAsync(int id, string status, string username, CancellationToken ct = default);
}
