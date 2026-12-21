using System.Data;

namespace FarolMl.Domain.Interfaces;

public interface IUserRepository
{
    Task<IReadOnlyList<UserPermissionDto>> ListPermissionsAsync(
        Guid companyId, CancellationToken ct = default);
    Task SavePermissionAsync(UserPermissionDto permission, CancellationToken ct = default);
    Task DeletePermissionAsync(Guid companyId, string username,
        CancellationToken ct = default);
    Task CascadeSuperUserAsync(Guid companyId, string username, CancellationToken ct = default);
    Task SaveConnectionAsync(Guid companyId, string username,
        string connectionMethod, string secondFactor,
        CancellationToken ct = default);
    Task<CredentialDto?> GetCredentialAsync(string username, CancellationToken ct = default);
    Task SaveCredentialAsync(CredentialDto credential, CancellationToken ct = default);
    Task RenameCredentialAsync(string oldUsername, string newUsername, CancellationToken ct = default);
    Task<IReadOnlyList<CredentialRequestDto>> ListRequestsAsync(CancellationToken ct = default);
    Task<Guid> CreateRequestAsync(CredentialRequestDto request, CancellationToken ct = default);
    Task ResolveRequestAsync(Guid id, string status, string username, CancellationToken ct = default);
}
