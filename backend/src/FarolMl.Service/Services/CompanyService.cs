using System.Globalization;
using System.Text;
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
    ISignupRepository signup,
    ICacheService cache,
    IMercadoLivreConnectionService mercadoLivre) : ICompanyService
{
    private int GeneratedPasswordLength =>
        Math.Max(10, config.GetValue("Passwords:GeneratedLength", 16));

    public Task<IReadOnlyList<CompanyResponseDto>> ListAsync(CancellationToken ct = default) =>
        cache.GetOrCreateAsync(CacheService.CompaniesKey, async () =>
        {
            var rows = await companies.ListAsync(ct);
            return mapper.Map<IReadOnlyList<CompanyResponseDto>>(rows);
        }, TimeSpan.FromMinutes(10), ct);

    public async Task<CreateCompanyResponseDto> CreateAsync(
        CreateCompanyRequestDto dto, CancellationToken ct = default)
    {
        var companyName = dto.CompanyName.Trim();
        var ownerName = dto.OwnerName.Trim();
        var email = dto.Email.Trim().ToLowerInvariant();
        var plan = dto.Plan.Trim().ToLowerInvariant();
        if (companyName.Length < 2)
            throw new AppException("Digite o nome da empresa.");
        if (ownerName.Length < 2)
            throw new AppException("Digite o nome do responsável pela empresa.");
        var at = email.IndexOf('@');
        if (at < 1 || email.IndexOf('.', at) < at + 2 || email.Contains(' '))
            throw new AppException("Digite um e-mail válido para o super usuário.");
        if (!DomainRules.IsValidPlan(plan))
            throw new AppException("Escolha um plano: Básico, Médio ou Completo.");
        if (dto.TemporaryPassword.Length is > 0 and < 8)
            throw new AppException(
                "A senha temporária precisa de pelo menos 8 caracteres, ou deixe o campo vazio para gerar uma.");
        if (await companies.IsSignupEmailTakenAsync(email, ct))
            throw new AppException(
                "Este e-mail já tem uma conta no FarolML.",
                "conflict", 409);

        var now = DateTime.UtcNow;
        var companyId = Guid.CreateVersion7();
        var temporaryPassword = dto.TemporaryPassword.Length > 0
            ? dto.TemporaryPassword
            : PasswordService.GeneratePassword(16);
        var provisioning = await keycloak.CreateUserAsync(
            email, email, temporaryPassword, "comum", companyId, ct,
            ownerName, ["UPDATE_PASSWORD"]);
        if (provisioning == KeycloakProvisioningStatus.Conflict)
            throw new AppException(
                "Este e-mail já tem um acesso criado no FarolML.",
                "identity_conflict", 409);
        if (provisioning != KeycloakProvisioningStatus.Created)
            throw new AppException(
                "Não foi possível liberar o acesso do super usuário agora. A empresa não foi criada; tente de novo em alguns instantes.",
                "identity_provisioning_failed", 503);

        var slug = Slugify(companyName);
        if (slug.Length < 2) slug = "loja";
        var created = false;
        for (var suffix = 1; suffix <= 20 && !created; suffix++)
        {
            var company = new CompanyDto
            {
                Id = companyId,
                Slug = suffix == 1 ? slug : $"{slug}-{suffix}",
                Name = companyName,
                Tagline = "Painel de anúncios · Mercado Livre",
                SuperUserUsername = email,
                SuperUserEmail = email,
                Plan = plan,
                UpdatedAt = now,
            };
            var permission = new UserPermissionDto
            {
                CompanyId = companyId,
                Username = email,
                Email = email,
                ConnectionMethod = "password",
                SecondFactor = "none",
            };
            DomainRules.GrantPlanPermissions(permission, plan);
            created = await signup.CreateCompanyAsync(
                company, permission,
                PasswordService.Hash(temporaryPassword), now, ct);
            if (!created
                && await companies.IsSignupEmailTakenAsync(email, ct))
                throw new AppException(
                    "Este e-mail já tem uma conta no FarolML.",
                    "conflict", 409);
        }
        if (!created)
            throw new AppException(
                "Não foi possível criar a empresa agora. Tente de novo.");

        await cache.InvalidateAsync(CacheService.CompaniesKey, ct);
        return new CreateCompanyResponseDto(
            true, companyId, companyName, email, email, plan,
            temporaryPassword, true);
    }

    private static string Slugify(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder();
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c)
                == UnicodeCategory.NonSpacingMark)
                continue;
            var lower = char.ToLowerInvariant(c);
            if (lower is >= 'a' and <= 'z' or >= '0' and <= '9')
                builder.Append(lower);
            else if (builder.Length > 0 && builder[^1] != '-')
                builder.Append('-');
        }
        return builder.ToString().Trim('-');
    }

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

    public async Task<ResetManagerPasswordResponseDto> ResetManagerPasswordAsync(
        Guid companyId, CancellationToken ct = default)
    {
        var company = await GetCompanyAsync(companyId, ct);
        var username = company.SuperUserUsername.Trim().ToLowerInvariant();
        if (username.Length == 0)
            throw new AppException(
                "Esta empresa ainda não tem super usuário cadastrado.");
        var temporaryPassword = PasswordService.GeneratePassword(16);
        var updated = await keycloak.UpdatePasswordAsync(
            username, temporaryPassword, ct, temporary: true);
        if (!updated)
            throw new AppException(
                "Não foi possível resetar a senha do super usuário agora. A senha atual continua valendo; tente de novo em alguns instantes.",
                "identity_provisioning_failed", 503);
        var credential = await users.GetCredentialAsync(username, ct)
            ?? new CredentialDto
            {
                Username = username,
                CompanyId = company.Id,
                Role = "comum",
            };
        credential.CompanyId = company.Id;
        credential.PasswordHash = PasswordService.Hash(temporaryPassword);
        credential.UpdatedAt = DateTime.UtcNow;
        await users.SaveCredentialAsync(credential, ct);
        await keycloak.RevokeUserSessionsAsync(username, ct);
        return new ResetManagerPasswordResponseDto(
            true, username, temporaryPassword, true);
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
        bool removeMercadoLivreLink = false,
        CancellationToken ct = default)
    {
        var company = await GetCompanyAsync(companyId, ct);
        if (!active && removeMercadoLivreLink)
            await mercadoLivre.DisconnectAsync(companyId, ct);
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
