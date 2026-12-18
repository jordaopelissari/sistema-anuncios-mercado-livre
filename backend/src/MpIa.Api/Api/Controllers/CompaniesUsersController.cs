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
    public async Task<SaveManagerResponseDto> SaveManager(
        string id, [FromBody] JsonElement body, CancellationToken ct)
    {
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

    [HttpPatch("{id}/active")]
    public async Task<ActionResult<object>> SetActive(
        string id, [FromBody] JsonElement body, CancellationToken ct)
    {
        var active = ControllerUtil.Bool(body, "active") ?? true;
        await service.SetActiveAsync(id, active, ControllerUtil.Str(body, "reason"), ct);
        return Ok(new { ok = true });
    }

    /// <summary>The super user is never deleted: only their ACCESS to the company is disabled.</summary>
    [HttpPatch("{id}/manager/access")]
    public async Task<ActionResult<object>> SetManagerDisabled(
        string id, [FromBody] JsonElement body, CancellationToken ct)
    {
        var disabled = ControllerUtil.Bool(body, "disabled") ?? false;
        await service.SetManagerDisabledAsync(id, disabled, ct);
        return Ok(new { ok = true });
    }
}

/// <summary>Users/permissions of a company and credential requests.</summary>
[ApiController]
public sealed class UsersController(IUserService service) : ControllerBase
{
    [HttpGet("api/companies/{companyId}/users")]
    public async Task<UserPermissionsResponseDto> ListPermissions(
        string companyId, CancellationToken ct) =>
        await service.ListPermissionsAsync(companyId, ct);

    [HttpPost("api/companies/{companyId}/users")]
    public async Task<ActionResult<object>> CreateUser(
        string companyId, [FromBody] JsonElement body, CancellationToken ct)
    {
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
        };
        await service.UpdatePermissionsAsync(companyId, username, dto, ct);
        return Ok(new { ok = true });
    }

    [HttpGet("api/credentials/requests")]
    public async Task<ActionResult<object>> ListRequests(CancellationToken ct)
    {
        var requests = await service.ListRequestsAsync(ct);
        return Ok(new { requests });
    }

    [HttpPost("api/credentials/requests")]
    public async Task<ActionResult<object>> CreateRequest(
        [FromBody] JsonElement body, CancellationToken ct)
    {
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
        var approve = ControllerUtil.Bool(body, "approve") ?? false;
        var newPassword = await service.ResolveRequestAsync(id, approve, ct);
        return Ok(new { ok = true, nova_senha = newPassword });
    }
}
