namespace FarolMl.Domain.Interfaces;

public interface IPermissionService
{
    Task<UserPermissionDto?> GetPermissionAsync(
        string companyId, string username, CancellationToken ct = default);
    Task<bool> CanManagePeopleAsync(
        string companyId, string username, bool isPlatformAdmin,
        CancellationToken ct = default);
    Task<bool> CanManageMercadoLivreConnectionAsync(
        string companyId, string username, bool isPlatformAdmin,
        CancellationToken ct = default);
    Task SaveConnectionAsync(
        string companyId, string username, string connectionMethod,
        string secondFactor, CancellationToken ct = default);
}
