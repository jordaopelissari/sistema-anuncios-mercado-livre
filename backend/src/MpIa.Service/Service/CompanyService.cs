using AutoMapper;
using MpIa.Domain;
using Microsoft.Extensions.Configuration;

namespace MpIa.Service;

/// <summary>Companies and banner (platform admin and super user).</summary>
public sealed class CompanyService(
    ICompanyRepository companies,
    IUserRepository users,
    IFileRepository files,
    IMapper mapper,
    IConfiguration config,
    KeycloakProvisioningService keycloak,
    CacheService cache) : ICompanyService
{
    private int GeneratedPasswordLength => config.GetValue("Passwords:GeneratedLength", 3);

    public Task<IReadOnlyList<CompanyDto>> ListAsync(CancellationToken ct = default) =>
        cache.GetOrCreateAsync(CacheService.CompaniesKey, async () =>
        {
            var rows = await companies.ListAsync(ct);
            return mapper.Map<IReadOnlyList<CompanyDto>>(rows);
        }, TimeSpan.FromMinutes(10), ct);

    private async Task<Company> GetCompanyAsync(string companyId, CancellationToken ct = default) =>
        await companies.GetAsync(companyId, ct)
        ?? throw new AppException($"Loja '{companyId}' não encontrada.");

    public async Task<BannerDto> GetBannerAsync(string companyId, CancellationToken ct = default)
    {
        var banner = await cache.GetAsync<BannerDto>(CacheService.BannerKey(companyId), ct);
        if (banner is not null) return banner;
        var company = await GetCompanyAsync(companyId, ct);
        banner = new BannerDto(
            company.Id, company.Name, company.Tagline, company.Theme, company.Logo,
            company.CustomLogoKey.Length == 0 ? "" : "/api/files/" + company.CustomLogoKey);
        await cache.SetAsync(CacheService.BannerKey(companyId), banner, TimeSpan.FromMinutes(10), ct);
        return banner;
    }

    public async Task UpdateBannerAsync(string companyId, UpdateBannerDto dto, CancellationToken ct = default)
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

    // The front SENDS the file for the backend to validate; who returns
    // the image to the site is the backend (GET /api/files/...). The front
    // never writes a file.
    public async Task UploadLogoAsync(string companyId, UploadLogoDto dto, CancellationToken ct = default)
    {
        var company = await GetCompanyAsync(companyId, ct);
        if (!dto.MimeType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            throw new AppException("O logo precisa ser uma imagem.");
        _ = Convert.FromBase64String(dto.DataBase64); // validates the content
        var key = $"logos/{company.Id}";
        await files.SaveAsync(new StoredFile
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

    // ── company super user (admin registers/replaces; never searches) ──────
    public async Task<SaveManagerResponseDto> SaveManagerAsync(
        string companyId, string username, string email, CancellationToken ct = default)
    {
        var company = await GetCompanyAsync(companyId, ct);
        username = username.Trim().ToLowerInvariant();
        email = email.Trim();
        if (!email.Contains('@'))
            throw new AppException("Digite um e-mail válido para o super usuário.");
        var alreadyManager = company.SuperUserUsername == username && company.SuperUserEmail.Length > 0;
        company.SuperUserUsername = username;
        company.SuperUserEmail = email;
        company.SuperUserDisabled = false;
        company.UpdatedAt = DateTime.UtcNow;
        await companies.UpdateAsync(company, ct);

        // The super user gets the permissions row (everything) and the credential.
        var permissions = await users.ListPermissionsAsync(company.Id, ct);
        var permission = permissions.FirstOrDefault(u => u.Username == username)
            ?? new UserPermission { CompanyId = company.Id, Username = username };
        permission.Email = email;
        DomainRules.GrantPlanPermissions(permission, company.Plan);
        await users.SavePermissionAsync(permission, ct);

        var generatedPassword = "";
        var cred = await users.GetCredentialAsync(username, ct);
        if (!alreadyManager || cred is null)
            generatedPassword = await GenerateNewPasswordAsync(username, company.Id, "comum", ct);

        // The user also needs to exist in Keycloak (it is what logs in).
        // If provisioning fails, the response says so — the admin creates
        // the user in the Keycloak console with the generated password.
        var provisioned = generatedPassword.Length == 0 || await keycloak.CreateUserAsync(
            username, email, generatedPassword, "comum", company.Id, ct);

        await InvalidateCompanyAsync(companyId, ct);
        return new SaveManagerResponseDto(true, username, email, true, generatedPassword, provisioned);
    }

    public async Task<(int WipedUsers, string GeneratedPassword, bool KeycloakProvisioned)> ReplaceManagerAsync(
        string companyId, string newUsername, CancellationToken ct = default)
    {
        var company = await GetCompanyAsync(companyId, ct);
        newUsername = newUsername.Trim().ToLowerInvariant();
        // Replacing the super user deletes the company's common users (MVP rule).
        var oldUsers = await users.ListPermissionsAsync(company.Id, ct);
        await companies.DeletePermissionsAsync(company.Id, ct);
        var oldEmail = company.SuperUserEmail;
        company.SuperUserUsername = newUsername;
        company.SuperUserDisabled = false;
        company.UpdatedAt = DateTime.UtcNow;
        await companies.UpdateAsync(company, ct);

        var permission = new UserPermission
            { CompanyId = company.Id, Username = newUsername, Email = oldEmail };
        DomainRules.GrantPlanPermissions(permission, company.Plan);
        await users.SavePermissionAsync(permission, ct);
        var password = await GenerateNewPasswordAsync(newUsername, company.Id, "comum", ct);
        var provisioned = await keycloak.CreateUserAsync(
            newUsername, oldEmail, password, "comum", company.Id, ct);
        await InvalidateCompanyAsync(companyId, ct);
        return (oldUsers.Count, password, provisioned);
    }

    public async Task SetActiveAsync(string companyId, bool active, string reason, CancellationToken ct = default)
    {
        var company = await GetCompanyAsync(companyId, ct);
        company.Active = active;
        company.InactiveReason = active ? "" : reason;
        company.UpdatedAt = DateTime.UtcNow;
        await companies.UpdateAsync(company, ct);
        await InvalidateCompanyAsync(companyId, ct);
    }

    /// <summary>Platform admin changes the store's plan by hand (while
    /// payment is not wired, this is how a client is released/upgraded):
    /// the super user's set is reapplied to the new plan and the
    /// cascade drops whatever the other users held above it.</summary>
    public async Task SetPlanAsync(
        string companyId, string plan, CancellationToken ct = default)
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

    public async Task SetManagerDisabledAsync(string companyId, bool disabled, CancellationToken ct = default)
    {
        var company = await GetCompanyAsync(companyId, ct);
        // The super user is never deleted: only their ACCESS to the company is disabled.
        company.SuperUserDisabled = disabled;
        company.UpdatedAt = DateTime.UtcNow;
        await companies.UpdateAsync(company, ct);
        await InvalidateCompanyAsync(companyId, ct);
    }

    /// <summary>
    /// Swaps the user's credential hash and returns the plain-text
    /// password — it only exists in this response (warn "write it down
    /// now"). Nothing is sent by e-mail from the panel: the password
    /// e-mail is Keycloak's. Without a credential yet, creates a new one.
    /// </summary>
    public async Task<string> GenerateNewPasswordAsync(
        string username, string companyId, string role, CancellationToken ct = default)
    {
        var password = PasswordService.GeneratePassword(GeneratedPasswordLength);
        var cred = await users.GetCredentialAsync(username, ct)
            ?? new Credential { Username = username, CompanyId = companyId, Role = role };
        cred.PasswordHash = PasswordService.Hash(password);
        cred.UpdatedAt = DateTime.UtcNow;
        await users.SaveCredentialAsync(cred, ct);
        return password;
    }

    private async Task InvalidateCompanyAsync(string companyId, CancellationToken ct)
    {
        await cache.InvalidateAsync(CacheService.CompaniesKey, ct);
        await cache.InvalidateAsync(CacheService.BannerKey(companyId), ct);
    }
}
