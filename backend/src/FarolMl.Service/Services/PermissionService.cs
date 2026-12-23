using FarolMl.Domain;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.Services;

public sealed class PermissionService(
    IUserRepository users,
    ICompanyRepository companies) : IPermissionService
{
    public async Task<UserPermissionDto?> GetPermissionAsync(
        Guid companyId, string username, CancellationToken ct = default)
    {
        var permissions = await users.ListPermissionsAsync(companyId, ct);
        return permissions.FirstOrDefault(u => u.Username == username);
    }

    public async Task<bool> CanManagePeopleAsync(
        Guid companyId, string username, bool isPlatformAdmin,
        CancellationToken ct = default)
    {
        if (isPlatformAdmin) return true;
        var company = await companies.GetAsync(companyId, ct);
        return company is not null
            && !company.SuperUserDisabled
            && company.SuperUserUsername == username;
    }

    public async Task<bool> CanManageMercadoLivreConnectionAsync(
        Guid companyId, string username, bool isPlatformAdmin,
        CancellationToken ct = default)
    {
        if (isPlatformAdmin) return true;
        var company = await companies.GetAsync(companyId, ct);
        if (company is null
            || company.SuperUserDisabled
            || company.SuperUserUsername != username)
            return false;
        var caller = await GetPermissionAsync(companyId, username, ct);
        return caller is { CanConnectMercadoLivre: true };
    }

    public Task SaveConnectionAsync(
        Guid companyId, string username, string connectionMethod,
        string secondFactor, CancellationToken ct = default) =>
        users.SaveConnectionAsync(
            companyId, username, connectionMethod,
            secondFactor == "totp" ? "totp" : "none", ct);
}
