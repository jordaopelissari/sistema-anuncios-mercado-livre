using AutoMapper;
using FarolMl.Domain;
using FarolMl.Domain.Enums;
using Microsoft.Extensions.Configuration;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.Services;

public sealed class CompanyService(
    ICompanyRepository companies,
    IUserRepository users,
    IFileRepository files,
    IMapper mapper,
    IConfiguration config,
    IKeycloakProvisioningService keycloak,
    ICacheService cache) : ICompanyService
{
    private int GeneratedPasswordLength => config.GetValue("Passwords:GeneratedLength", 3);

    public Task<IReadOnlyList<CompanyResponseDto>> ListAsync(CancellationToken ct = default) =>
        cache.GetOrCreateAsync(CacheService.CompaniesKey, async () =>
        {
            var rows = await companies.ListAsync(ct);
            return mapper.Map<IReadOnlyList<CompanyResponseDto>>(rows);
        }, TimeSpan.FromMinutes(10), ct);

    private async Task<CompanyDto> GetCompanyAsync(Guid companyId, CancellationToken ct = default) =>
        await companies.GetAsync(companyId, ct)
        ?? throw new AppException("Loja não encontrada.", "not_found", 404);

    public async Task<BannerDto> GetBannerAsync(Guid companyId, CancellationToken ct = default)
    {
        var banner = await cache.GetAsync<BannerDto>(CacheService.BannerKey(companyId), ct);
        if (banner is not null) return banner;
        var company = await GetCompanyAsync(companyId, ct);
        banner = new BannerDto(
            company.Id, company.Name, company.Tagline, company.Theme, company.Logo,
            company.CustomLogoKey is null ? "" : "/api/v1/files/" + company.CustomLogoKey);
        await cache.SetAsync(CacheService.BannerKey(companyId), banner, TimeSpan.FromMinutes(10), ct);
        return banner;
    }

    public async Task UpdateBannerAsync(Guid companyId, UpdateBannerDto dto, CancellationToken ct = default)
    {
        var company = await GetCompanyAsync(companyId, ct);
        company.Name = dto.CompanyName;
        company.Tagline = dto.Tagline;
        company.Theme = dto.Theme;
        company.Logo = dto.Logo;
        company.UpdatedAt = DateTime.UtcNow;
        await companies.UpdateAsync(company, ct);
        await InvalidateCompanyAsync(companyId, ct);
    }

    public async Task UploadLogoAsync(Guid companyId, UploadLogoDto dto, CancellationToken ct = default)
    {
        var company = await GetCompanyAsync(companyId, ct);
        if (!dto.MimeType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            throw new AppException("O logo precisa ser uma imagem.");
        _ = Convert.FromBase64String(dto.DataBase64);
        var key = Guid.CreateVersion7();
        await files.SaveAsync(new StoredFileDto
        {
            Key = key,
            MimeType = dto.MimeType,
            ContentBase64 = dto.DataBase64,
            UpdatedAt = DateTime.UtcNow,
        }, ct);
        company.Logo = "personalizado";
        company.CustomLogoKey = key;
        company.UpdatedAt = DateTime.UtcNow;
        await companies.UpdateAsync(company, ct);
        await InvalidateCompanyAsync(companyId, ct);
    }

    public async Task<SaveManagerResponseDto> SaveManagerAsync(
        Guid companyId, string username, string email, CancellationToken ct = default)
    {
        var company = await GetCompanyAsync(companyId, ct);
        username = username.Trim().ToLowerInvariant();
        email = email.Trim();
        if (!email.Contains('@'))
            throw new AppException("Digite um e-mail válido para o super usuário.");
        var previousManager = company.SuperUserUsername;
        var alreadyManager = previousManager == username && company.SuperUserEmail.Length > 0;
        company.SuperUserUsername = username;
        company.SuperUserEmail = email;
        company.SuperUserDisabled = false;
        company.UpdatedAt = DateTime.UtcNow;
        await companies.UpdateAsync(company, ct);

        var permissions = await users.ListPermissionsAsync(company.Id, ct);
        var permission = permissions.FirstOrDefault(u => u.Username == username)
            ?? new UserPermissionDto { CompanyId = company.Id, Username = username };
        permission.Email = email;
        DomainRules.GrantPlanPermissions(permission, company.Plan);
        await users.SavePermissionAsync(permission, ct);

        var generatedPassword = "";
        var cred = await users.GetCredentialAsync(username, ct);
        if (!alreadyManager || cred is null)
            generatedPassword = await GenerateNewPasswordAsync(username, company.Id, "comum", ct);

        var provisioned = generatedPassword.Length == 0 || await keycloak.CreateUserAsync(
            username, email, generatedPassword, "comum", company.Id, ct)
            == KeycloakProvisioningStatus.Created;

        if (previousManager.Length > 0 && previousManager != username)
        {
            await users.DeletePermissionAsync(
                companyId, previousManager, ct);
            await RevokeRemovedUsersAsync(
                companyId, [previousManager], ct);
        }
        await InvalidateCompanyAsync(companyId, ct);
        return new SaveManagerResponseDto(true, username, email, true, generatedPassword, provisioned);
    }

    public async Task<(int WipedUsers, string GeneratedPassword,
        bool KeycloakProvisioned,
        IReadOnlyList<string> RemovedUsernames)> ReplaceManagerAsync(
        Guid companyId, string newUsername, CancellationToken ct = default)
    {
        var company = await GetCompanyAsync(companyId, ct);
        newUsername = newUsername.Trim().ToLowerInvariant();

        var oldUsers = await users.ListPermissionsAsync(company.Id, ct);
        await companies.DeletePermissionsAsync(company.Id, ct);
        var oldEmail = company.SuperUserEmail;
        company.SuperUserUsername = newUsername;
        company.SuperUserDisabled = false;
        company.UpdatedAt = DateTime.UtcNow;
        await companies.UpdateAsync(company, ct);

        var permission = new UserPermissionDto
            { CompanyId = company.Id, Username = newUsername, Email = oldEmail };
        DomainRules.GrantPlanPermissions(permission, company.Plan);
        await users.SavePermissionAsync(permission, ct);
        var password = await GenerateNewPasswordAsync(newUsername, company.Id, "comum", ct);
        var provisioned = await keycloak.CreateUserAsync(
            newUsername, oldEmail, password, "comum", company.Id, ct)
            == KeycloakProvisioningStatus.Created;
        var removed = oldUsers.Select(u => u.Username)
            .Where(u => u != newUsername)
            .Distinct()
            .ToList();
        await RevokeRemovedUsersAsync(companyId, removed, ct);
        await InvalidateCompanyAsync(companyId, ct);
        return (oldUsers.Count, password, provisioned, removed);
    }

    public async Task<IReadOnlyList<string>> SetActiveAsync(
        Guid companyId, bool active, string reason,
        CancellationToken ct = default)
    {
        var company = await GetCompanyAsync(companyId, ct);
        company.Active = active;
        company.InactiveReason = active ? "" : reason;
        company.UpdatedAt = DateTime.UtcNow;
        await companies.UpdateAsync(company, ct);
        await InvalidateCompanyAsync(companyId, ct);
        if (active) return [];
        var members = await users.ListPermissionsAsync(companyId, ct);
        var usernames = members.Select(u => u.Username)
            .Distinct().ToList();
        foreach (var username in usernames)
            await keycloak.RevokeUserSessionsAsync(username, ct);
        return usernames;
    }

    private async Task RevokeRemovedUsersAsync(
        Guid companyId, IReadOnlyList<string> removed,
        CancellationToken ct)
    {
        if (removed.Count == 0) return;
        var all = await companies.ListAsync(ct);
        foreach (var username in removed)
        {
            await keycloak.RevokeUserSessionsAsync(username, ct);
            var stillMember = all.Any(c => c.Id != companyId
                && c.Members.Contains(username));
            if (!stillMember)
                await keycloak.SetUserEnabledAsync(username, false, ct);
        }
    }

    public async Task SetPlanAsync(
        Guid companyId, string plan, CancellationToken ct = default)
    {
        plan = plan.Trim().ToLowerInvariant();
        if (!DomainRules.IsValidPlan(plan))
            throw new AppException("Plano inválido: basic, medium ou complete.");
        var company = await GetCompanyAsync(companyId, ct);
        await companies.SetPlanAsync(companyId, plan, DateTime.UtcNow, ct);
        var permissions = await users.ListPermissionsAsync(companyId, ct);
        var manager = permissions.FirstOrDefault(
            u => u.Username == company.SuperUserUsername);
        if (manager is not null)
        {
            DomainRules.GrantPlanPermissions(manager, plan);
            await users.SavePermissionAsync(manager, ct);
            await users.CascadeSuperUserAsync(
                companyId, company.SuperUserUsername, ct);
        }
        await InvalidateCompanyAsync(companyId, ct);
    }

    public async Task<string> SetManagerDisabledAsync(
        Guid companyId, bool disabled, CancellationToken ct = default)
    {
        var company = await GetCompanyAsync(companyId, ct);

        company.SuperUserDisabled = disabled;
        company.UpdatedAt = DateTime.UtcNow;
        await companies.UpdateAsync(company, ct);
        if (disabled)
            await keycloak.RevokeUserSessionsAsync(
                company.SuperUserUsername, ct);
        await InvalidateCompanyAsync(companyId, ct);
        return company.SuperUserUsername;
    }

    public async Task<string> GenerateNewPasswordAsync(
        string username, Guid companyId, string role, CancellationToken ct = default)
    {
        var password = PasswordService.GeneratePassword(GeneratedPasswordLength);
        var cred = await users.GetCredentialAsync(username, ct)
            ?? new CredentialDto { Username = username, CompanyId = companyId, Role = role };
        cred.PasswordHash = PasswordService.Hash(password);
        cred.UpdatedAt = DateTime.UtcNow;
        await users.SaveCredentialAsync(cred, ct);
        return password;
    }

    private async Task InvalidateCompanyAsync(Guid companyId, CancellationToken ct)
    {
        await cache.InvalidateAsync(CacheService.CompaniesKey, ct);
        await cache.InvalidateAsync(CacheService.BannerKey(companyId), ct);
    }
}
