using AutoMapper;
using MpIa.Domain;

namespace MpIa.Service;

/// <summary>Users/permissions and credential requests.</summary>
public sealed class UserService(
    IUserRepository users,
    ICompanyRepository companies,
    IMapper mapper,
    ICompanyService companyService,
    KeycloakProvisioningService keycloak) : IUserService
{
    private const int UsersPerCompanyLimit = 10;

    public async Task<UserPermissionsResponseDto> ListPermissionsAsync(
        string companyId, CancellationToken ct = default)
    {
        var rows = await users.ListPermissionsAsync(companyId, ct);
        return new UserPermissionsResponseDto(
            mapper.Map<IReadOnlyList<UserPermissionsDto>>(rows),
            UsersPerCompanyLimit,
            rows.Count);
    }

    public async Task<(string Username, string GeneratedPassword, bool KeycloakProvisioned)> CreateUserAsync(
        string companyId, string username, string email, CancellationToken ct = default)
    {
        username = username.Trim().ToLowerInvariant();
        email = email.Trim();
        if (username.Length < 3)
            throw new AppException("O usuário precisa de pelo menos 3 caracteres.");
        if (!email.Contains('@'))
            throw new AppException("Digite um e-mail válido para o usuário.");
        if (await users.GetCredentialAsync(username, ct) is not null)
            throw new AppException("Esse usuário já existe.");
        if ((await users.ListPermissionsAsync(companyId, ct)).Count >= UsersPerCompanyLimit)
            throw new AppException("Limite de usuários da loja atingido.");

        var permission = new UserPermission { CompanyId = companyId, Username = username, Email = email };
        DomainRules.GrantDefaultPermissionsForNewUser(permission);
        await users.SavePermissionAsync(permission, ct);
        // The password is GENERATED (never typed) and told only once, in the response.
        var password = await companyService.GenerateNewPasswordAsync(username, companyId, "comum", ct);
        var provisioned = await keycloak.CreateUserAsync(username, email, password, "comum", companyId, ct);
        return (username, password, provisioned);
    }

    public async Task UpdatePermissionsAsync(
        string companyId, string username, UpdatePermissionsDto dto, CancellationToken ct = default)
    {
        username = username.Trim().ToLowerInvariant();
        var rows = await users.ListPermissionsAsync(companyId, ct);
        var user = rows.FirstOrDefault(x => x.Username == username)
            ?? throw new AppException("Usuário não encontrado nesta loja.");

        if (dto.CreateAds is not null) user.CanCreateAds = dto.CreateAds.Value;
        if (dto.PublishAds is not null) user.CanPublishAds = dto.PublishAds.Value;
        if (dto.ChangePrice is not null) user.CanChangePrice = dto.ChangePrice.Value;
        if (dto.EditIdentity is not null) user.CanEditIdentity = dto.EditIdentity.Value;
        if (dto.EditBanner is not null) user.CanEditBanner = dto.EditBanner.Value;
        if (dto.EditMargin is not null) user.CanEditMargin = dto.EditMargin.Value;
        if (dto.EditPhotoLimit is not null) user.CanEditPhotoLimit = dto.EditPhotoLimit.Value;
        if (dto.EditAiThreshold is not null) user.CanEditAiIndex = dto.EditAiThreshold.Value;
        if (dto.ValidatePrice is not null) user.CanValidatePrice = dto.ValidatePrice.Value;
        if (dto.ViewReports is not null) user.CanViewReports = dto.ViewReports.Value;
        if (dto.AnswerQuestions is not null)
            user.CanAnswerQuestions = dto.AnswerQuestions.Value;
        if (dto.UseAnswerSuggestion is not null)
            user.CanUseAnswerSuggestion = dto.UseAnswerSuggestion.Value;
        if (dto.ConnectMercadoLivre is not null)
            user.CanConnectMercadoLivre = dto.ConnectMercadoLivre.Value;
        if (dto.UseBarcodeLookup is not null)
            user.CanUseBarcodeLookup = dto.UseBarcodeLookup.Value;
        if (dto.UseCatalogDispute is not null)
            user.CanUseCatalogDispute = dto.UseCatalogDispute.Value;
        if (dto.UseAiPhoto is not null)
            user.CanUseAiPhoto = dto.UseAiPhoto.Value;
        // Plan ceiling: the super user only grants inside the store's
        // plan — a function above the plan is refused here on the
        // server, not just locked on the screen.
        var company = await companies.GetAsync(companyId, ct)
            ?? throw new AppException($"Loja '{companyId}' não encontrada.");
        var ceiling = new UserPermission();
        DomainRules.GrantPlanPermissions(ceiling, company.Plan);
        bool AbovePlan(bool granted, bool allowed) => granted && !allowed;
        if (AbovePlan(user.CanCreateAds, ceiling.CanCreateAds)
            || AbovePlan(user.CanPublishAds, ceiling.CanPublishAds)
            || AbovePlan(user.CanChangePrice, ceiling.CanChangePrice)
            || AbovePlan(user.CanEditIdentity, ceiling.CanEditIdentity)
            || AbovePlan(user.CanEditBanner, ceiling.CanEditBanner)
            || AbovePlan(user.CanEditMargin, ceiling.CanEditMargin)
            || AbovePlan(user.CanEditPhotoLimit, ceiling.CanEditPhotoLimit)
            || AbovePlan(user.CanEditAiIndex, ceiling.CanEditAiIndex)
            || AbovePlan(user.CanValidatePrice, ceiling.CanValidatePrice)
            || AbovePlan(user.CanViewReports, ceiling.CanViewReports)
            || AbovePlan(user.CanAnswerQuestions, ceiling.CanAnswerQuestions)
            || AbovePlan(user.CanUseAnswerSuggestion, ceiling.CanUseAnswerSuggestion)
            || AbovePlan(user.CanConnectMercadoLivre, ceiling.CanConnectMercadoLivre)
            || AbovePlan(user.CanUseBarcodeLookup, ceiling.CanUseBarcodeLookup)
            || AbovePlan(user.CanUseCatalogDispute, ceiling.CanUseCatalogDispute)
            || AbovePlan(user.CanUseAiPhoto, ceiling.CanUseAiPhoto))
            throw new AppException(
                "Esta função não entra no plano atual da loja — suba de plano para liberar.");
        user.UpdatedAt = DateTime.UtcNow;
        await users.SavePermissionAsync(user, ct);

        // Cascade: if the SUPER USER lost a function, whoever they granted
        // loses it too (nobody keeps a permission the granter does not have).
        if (username == company.SuperUserUsername)
            await users.CascadeSuperUserAsync(companyId, username, ct);
    }

    // ── credential requests ──────────────────────────────────────────────────
    public async Task<int> CreateRequestAsync(
        string companyId, string username, string kind, string newUsername,
        CancellationToken ct = default)
    {
        var request = new CredentialRequest
        {
            CompanyId = companyId,
            Username = username,
            Type = kind,
            NewUsername = newUsername,
        };
        return await users.CreateRequestAsync(request, ct);
    }

    public async Task<IReadOnlyList<CredentialRequestDto>> ListRequestsAsync(
        CancellationToken ct = default)
    {
        var rows = await users.ListRequestsAsync(ct);
        return mapper.Map<IReadOnlyList<CredentialRequestDto>>(rows);
    }

    public async Task<string> ResolveRequestAsync(
        int id, bool approve, CancellationToken ct = default)
    {
        var rows = await users.ListRequestsAsync(ct);
        var request = rows.FirstOrDefault(r => r.Id == id)
            ?? throw new AppException("Solicitação não encontrada.");
        var newPassword = "";
        if (approve)
        {
            if (request.Type == "login" && !string.IsNullOrWhiteSpace(request.NewUsername))
            {
                await users.RenameCredentialAsync(request.Username, request.NewUsername, ct);
                request.Username = request.NewUsername;
            }
            // Approving swaps the hash on the spot and returns the new password ONCE.
            newPassword = await companyService.GenerateNewPasswordAsync(request.Username, request.CompanyId, "comum", ct);
            await keycloak.UpdatePasswordAsync(request.Username, newPassword, ct);
            await users.ResolveRequestAsync(id, "concluida", request.Username, ct);
        }
        else
        {
            await users.ResolveRequestAsync(id, "recusada", request.Username, ct);
        }
        return newPassword;
    }
}
