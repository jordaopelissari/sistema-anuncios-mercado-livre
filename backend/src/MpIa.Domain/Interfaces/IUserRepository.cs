using System.Data;

namespace MpIa.Domain.Interfaces;

public interface IUserRepository
{
    Task<IReadOnlyList<UserPermission>> ListPermissionsAsync(
        string companyId, CancellationToken ct = default);
    Task SavePermissionAsync(UserPermission permission, CancellationToken ct = default);
    Task CascadeSuperUserAsync(string companyId, string username, CancellationToken ct = default);
    Task SaveConnectionAsync(string companyId, string username,
        string connectionMethod, string secondFactor,
        CancellationToken ct = default);
    Task<Credential?> GetCredentialAsync(string username, CancellationToken ct = default);
    Task SaveCredentialAsync(Credential credential, CancellationToken ct = default);
    Task RenameCredentialAsync(string oldUsername, string newUsername, CancellationToken ct = default);
    Task<IReadOnlyList<CredentialRequest>> ListRequestsAsync(CancellationToken ct = default);
    Task<int> CreateRequestAsync(CredentialRequest request, CancellationToken ct = default);
    Task ResolveRequestAsync(int id, string status, string username, CancellationToken ct = default);
}
