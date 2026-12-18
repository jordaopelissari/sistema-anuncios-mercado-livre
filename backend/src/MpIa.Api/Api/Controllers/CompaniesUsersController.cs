using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using MpIa.Domain;

namespace MpIa.Api.Api.Controllers;

/// <summary>Companies, banner and control super user.</summary>
[ApiController]
[Route("api/companies")]
public sealed class CompaniesController(ICompanyService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<object>> List(CancellationToken ct)
    {
        var companies = await service.ListAsync(ct);
        // A store user sees ONLY his own store, without platform-
        // internal fields (the super user's e-mail and the Mercado
        // Livre rate-limit override are the platform admin's). The
        // super-user indication itself (manager_username) stays: it
        // is how the store knows who its super admin is.
        var username = ControllerUtil.Username(User);
        if (!ControllerUtil.IsPlatformAdmin(User) && username.Length > 0)
            companies = companies
                .Where(c => c.Members.Contains(username))
                .Select(c => c with
                {
                    ManagerEmail = "",
                    MlRequestsPerSecondOverride = null,
                    MlMaxConcurrentOverride = null,
                })
                .ToList();
        return Ok(new { stores = companies });
    }

    [HttpGet("{id}/banner")]
    public async Task<ActionResult<object>> GetBanner(string id, CancellationToken ct)
    {
        var banner = await service.GetBannerAsync(id, ct);
        return Ok(new { banner });
    }

    [HttpPut("{id}/banner")]
    public async Task<ActionResult<object>> UpdateBanner(
        string id, [FromBody] UpdateBannerDto dto, CancellationToken ct)
    {
        await service.UpdateBannerAsync(id, dto, ct);
        return Ok(new { ok = true });
    }

    /// <summary>
    /// The front SENDS the logo for the backend to validate; who returns
    /// the image to the site is the backend (GET /api/files/...). The front
    /// never writes a file.
    /// </summary>
    [HttpPost("{id}/logo")]
    public async Task<ActionResult<object>> UploadLogo(
        string id, [FromBody] UploadLogoDto dto, CancellationToken ct)
    {
        await service.UploadLogoAsync(id, dto, ct);
        return Ok(new { ok = true });
    }

    /// <summary>
    /// Registers (or updates) the company's control super user. The password
    /// is GENERATED and returned only once in senha_gerada; the user is
    /// also created in Keycloak (keycloak_provisioned says whether it worked).
    /// </summary>
    [HttpPost("{id}/manager")]
    public async Task<ActionResult<SaveManagerResponseDto>> SaveManager(
        string id, [FromBody] JsonElement body, CancellationToken ct)
    {
        // Registering/replacing a store's super user, (in)activating
        // the account and disabling the super user's access are the
        // platform admin's commercial acts — never the store's.
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        var username = ControllerUtil.Str(body, "username");
        if (string.IsNullOrWhiteSpace(username))
            throw new AppException("Campo 'username' é obrigatório.");
        var email = ControllerUtil.Str(body, "email");
        if (string.IsNullOrWhiteSpace(email))
            throw new AppException("Campo 'email' é obrigatório.");
        return await service.SaveManagerAsync(id, username, email, ct);
    }

    /// <summary>Replacing the super user deletes the company's common users (MVP rule).</summary>
    [HttpPost("{id}/manager/replace")]
    public async Task<ActionResult<object>> ReplaceManager(
        string id, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        var next = ControllerUtil.Str(body, "new_manager_username");
        if (string.IsNullOrWhiteSpace(next))
            throw new AppException("Campo 'newManagerUsername' é obrigatório.");
        var (wiped, password, provisioned) = await service.ReplaceManagerAsync(id, next, ct);
        return Ok(new
        {
            ok = true,
            wiped_users = wiped,
            senha_gerada = password,
            keycloak_provisioned = provisioned,
        });
    }

    /// <summary>Platform admin changes the store's plan by hand:
    /// basic | medium | complete. The super user's permission set is
    /// reapplied and the cascade drops what is above the new plan.</summary>
    [HttpPatch("{id}/plan")]
    public async Task<ActionResult<object>> SetPlan(
        string id, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        await service.SetPlanAsync(id, ControllerUtil.Str(body, "plan"), ct);
        return Ok(new { ok = true });
    }

    [HttpPatch("{id}/active")]
    public async Task<ActionResult<object>> SetActive(
        string id, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        var active = ControllerUtil.Bool(body, "active") ?? true;
        await service.SetActiveAsync(id, active, ControllerUtil.Str(body, "reason"), ct);
        return Ok(new { ok = true });
    }

    /// <summary>The super user is never deleted: only their ACCESS to the company is disabled.</summary>
    [HttpPatch("{id}/manager/access")]
    public async Task<ActionResult<object>> SetManagerDisabled(
        string id, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        var disabled = ControllerUtil.Bool(body, "disabled") ?? false;
        await service.SetManagerDisabledAsync(id, disabled, ct);
        return Ok(new { ok = true });
    }
}

/// <summary>Users/permissions of a company and credential requests.</summary>
[ApiController]
public sealed class UsersController(
    IUserService service, ICompanyRepository companies,
    IUserRepository users) : ControllerBase
{
    // Who may manage a store's people: the platform admin, or that
    // store's own super user of control (and only while enabled).
    private async Task<bool> CanManagePeopleAsync(
        string companyId, CancellationToken ct)
    {
        if (ControllerUtil.IsPlatformAdmin(User)) return true;
        var company = await companies.GetAsync(companyId, ct);
        return company is not null
            && !company.SuperUserDisabled
            && company.SuperUserUsername == ControllerUtil.Username(User);
    }

    [HttpGet("api/companies/{companyId}/users")]
    public async Task<ActionResult<UserPermissionsResponseDto>> ListPermissions(
        string companyId, CancellationToken ct)
    {
        // The store's own users read their releases; another store's
        // people are not theirs to see. Membership is the permissions
        // row itself (sp_company_get does not carry the member list).
        var permissions = await service.ListPermissionsAsync(companyId, ct);
        if (!await CanManagePeopleAsync(companyId, ct)
            && permissions.Users.All(
                u => u.Username != ControllerUtil.Username(User)))
            return StatusCode(403, new
            {
                error = "Você não faz parte desta conta.",
            });
        return permissions;
    }

    [HttpPost("api/companies/{companyId}/users")]
    public async Task<ActionResult<object>> CreateUser(
        string companyId, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!await CanManagePeopleAsync(companyId, ct))
            return StatusCode(403, new
            {
                error = "Só o super usuário desta conta cadastra usuários nela.",
            });
        var username = ControllerUtil.Str(body, "username");
        if (string.IsNullOrWhiteSpace(username))
            throw new AppException("Campo 'username' é obrigatório.");
        var email = ControllerUtil.Str(body, "email");
        if (string.IsNullOrWhiteSpace(email))
            throw new AppException("Campo 'email' é obrigatório.");
        var (user, password, provisioned) = await service.CreateUserAsync(companyId, username, email, ct);
        return Ok(new
        {
            ok = true,
            username = user,
            senha_gerada = password,
            keycloak_provisioned = provisioned,
        });
    }

    [HttpPatch("api/companies/{companyId}/users/{username}/permissions")]
    public async Task<ActionResult<object>> UpdatePermissions(
        string companyId, string username, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!await CanManagePeopleAsync(companyId, ct))
            return StatusCode(403, new
            {
                error = "Só o super usuário desta conta faz as liberações nela.",
            });
        var dto = new UpdatePermissionsDto
        {
            CreateAds = ControllerUtil.Bool(body, "create_ads"),
            PublishAds = ControllerUtil.Bool(body, "publish_ads"),
            ChangePrice = ControllerUtil.Bool(body, "change_price"),
            EditIdentity = ControllerUtil.Bool(body, "edit_identity"),
            EditBanner = ControllerUtil.Bool(body, "edit_banner"),
            EditMargin = ControllerUtil.Bool(body, "edit_margin"),
            EditPhotoLimit = ControllerUtil.Bool(body, "edit_photo_limit"),
            EditAiThreshold = ControllerUtil.Bool(body, "edit_ai_threshold"),
            ValidatePrice = ControllerUtil.Bool(body, "validate_price"),
            ViewReports = ControllerUtil.Bool(body, "view_reports"),
            AnswerQuestions = ControllerUtil.Bool(body, "answer_questions"),
            UseAnswerSuggestion = ControllerUtil.Bool(body, "use_answer_suggestion"),
            ConnectMercadoLivre = ControllerUtil.Bool(body, "connect_mercado_livre"),
            UseBarcodeLookup = ControllerUtil.Bool(body, "use_barcode_lookup"),
            UseCatalogDispute = ControllerUtil.Bool(body, "use_catalog_dispute"),
            UseAiPhoto = ControllerUtil.Bool(body, "use_ai_photo"),
        };
        await service.UpdatePermissionsAsync(companyId, username, dto, ct);
        return Ok(new { ok = true });
    }

    /// <summary>The user's own connection choice (Configurações):
    /// google SSO or e-mail+password, and the second factor
    /// (none | totp | passkey). Only the user himself — or the
    /// platform admin — changes it. The actual TOTP/passkey enrolment
    /// happens in Keycloak (required action on next login / account
    /// console); here the choice is recorded.</summary>
    [HttpPatch("api/companies/{companyId}/users/{username}/connection")]
    public async Task<ActionResult<object>> SaveConnection(
        string companyId, string username,
        [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User)
            && ControllerUtil.Username(User) != username)
            return StatusCode(403, new
            {
                error = "A forma de conexão é do próprio usuário.",
            });
        var method = ControllerUtil.Str(body, "connection_method");
        var second = ControllerUtil.Str(body, "second_factor");
        if (method is not ("google" or "password")
            || second is not ("none" or "totp" or "passkey"))
            throw new AppException("Forma de conexão inválida.");
        await users.SaveConnectionAsync(
            companyId, username, method,
            method == "google" ? "none" : second, ct);
        return Ok(new { ok = true });
    }

    [HttpGet("api/credentials/requests")]
    public async Task<ActionResult<object>> ListRequests(CancellationToken ct)
    {
        var requests = await service.ListRequestsAsync(ct);
        // A store user only ever sees requests about HIMSELF (the
        // approval card); the platform admin sees them all.
        if (!ControllerUtil.IsPlatformAdmin(User))
        {
            var username = ControllerUtil.Username(User);
            requests = requests.Where(r => r.Username == username).ToList();
        }
        return Ok(new { requests });
    }

    [HttpPost("api/credentials/requests")]
    public async Task<ActionResult<object>> CreateRequest(
        [FromBody] JsonElement body, CancellationToken ct)
    {
        // Asking to reset/rename a super user's credential is the
        // platform admin's exceptional act; the super user approves.
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        var companyId = ControllerUtil.Str(body, "store_id");
        if (string.IsNullOrWhiteSpace(companyId))
            throw new AppException("Campo 'storeId' é obrigatório.");
        var username = User.FindFirst("preferred_username")?.Value
            ?? User.Identity?.Name
            ?? ControllerUtil.Str(body, "username");
        var kind = ControllerUtil.Str(body, "kind");
        if (string.IsNullOrWhiteSpace(kind))
            throw new AppException("Campo 'kind' é obrigatório.");
        var id = await service.CreateRequestAsync(
            companyId, username, kind, ControllerUtil.Str(body, "new_username"), ct);
        return Ok(new { ok = true, id });
    }

    [HttpPost("api/credentials/requests/{id:int}/resolve")]
    public async Task<ActionResult<object>> ResolveRequest(
        int id, [FromBody] JsonElement body, CancellationToken ct)
    {
        // Only the user the request is ABOUT approves/refuses it —
        // nobody approves a password change for someone else.
        var requests = await service.ListRequestsAsync(ct);
        var request = requests.FirstOrDefault(r => r.Id == id);
        if (request is null)
            throw new AppException("Solicitação não encontrada.");
        if (request.Username != ControllerUtil.Username(User))
            return StatusCode(403, new
            {
                error = "Só o próprio usuário responde a esta solicitação.",
            });
        var approve = ControllerUtil.Bool(body, "approve") ?? false;
        var newPassword = await service.ResolveRequestAsync(id, approve, ct);
        return Ok(new { ok = true, nova_senha = newPassword });
    }
}
