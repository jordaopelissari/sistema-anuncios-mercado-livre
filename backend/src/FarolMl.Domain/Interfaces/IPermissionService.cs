namespace FarolMl.Domain.Interfaces;

public interface IPermissionService
{
    Task<UserPermissionDto?> GetPermissionAsync(
        Guid companyId, string username, CancellationToken ct = default);
    Task<bool> CanManagePeopleAsync(
        Guid companyId, string username, bool isPlatformAdmin,
        CancellationToken ct = default);
    Task<bool> CanManageMercadoLivreConnectionAsync(
        Guid companyId, string username, bool isPlatformAdmin,
        CancellationToken ct = default);
    Task SaveConnectionAsync(
        Guid companyId, string username, string connectionMethod,
        string secondFactor, CancellationToken ct = default);
}
