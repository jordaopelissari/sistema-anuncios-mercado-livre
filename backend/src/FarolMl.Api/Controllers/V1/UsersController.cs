using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using FarolMl.Domain;
using FarolMl.Api.Filters;
using FarolMl.Api.Middlewares;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Controllers.V1;

[ApiController]
public sealed class UsersController(
    IUserService service, IPermissionService permissions,
    IKeycloakProvisioningService provisioning) : ControllerBase
{
    private Task<bool> CanManagePeopleAsync(
        Guid companyId, CancellationToken ct) =>
        permissions.CanManagePeopleAsync(
            companyId, ControllerUtil.Username(User),
            ControllerUtil.IsPlatformAdmin(User), ct);

    [HttpGet("api/v1/companies/{companyId:guid}/users")]
    public async Task<ActionResult<UserPermissionsResponseDto>> ListPermissions(
        Guid companyId, CancellationToken ct)
    {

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

    [HttpPost("api/v1/companies/{companyId:guid}/users")]
    public async Task<ActionResult<object>> CreateUser(
        Guid companyId, [FromBody] JsonElement body, CancellationToken ct)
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
        var connectionMethod = ControllerUtil.Str(body, "connection_method");
        if (connectionMethod.Length == 0) connectionMethod = "password";
        if (connectionMethod is not ("google" or "password"))
            throw new AppException("Forma de conexão inválida.");
        var (user, password, provisioned) = await service.CreateUserAsync(companyId, username, email, connectionMethod, ct);
        return Ok(new
        {
            ok = true,
            username = user,
            senha_gerada = connectionMethod == "google" ? "" : password,
            connection_method = connectionMethod,
            keycloak_provisioned = provisioned,
        });
    }

    [HttpPatch("api/v1/companies/{companyId:guid}/users/{username}/permissions")]
    public async Task<ActionResult<object>> UpdatePermissions(
        Guid companyId, string username, [FromBody] JsonElement body, CancellationToken ct)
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

    [RequireStepUp]
    [HttpPatch("api/v1/companies/{companyId:guid}/users/{username}/connection")]
    public async Task<ActionResult<object>> SaveConnection(
        Guid companyId, string username,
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
        var current = await permissions.GetPermissionAsync(
            companyId, username, ct);
        if (current is null)
            throw new AppException(
                "Usuário não encontrado nesta loja.", "not_found", 404);
        if (!string.Equals(current.ConnectionMethod, method,
                StringComparison.OrdinalIgnoreCase))
            throw new AppException(
                "A forma de conexão é escolhida no cadastro e não pode ser trocada depois.",
                "connection_method_locked", 409);
        await permissions.SaveConnectionAsync(
            companyId, username, current.ConnectionMethod,
            current.ConnectionMethod == "google" ? "none" : second, ct);
        if (current.ConnectionMethod == "password" && second == "passkey")
            await provisioning.AddRequiredActionAsync(
                username, "webauthn-register", ct);
        else if (current.ConnectionMethod == "password" && second == "totp")
            await provisioning.AddRequiredActionAsync(
                username, "CONFIGURE_TOTP", ct);
        return Ok(new { ok = true });
    }

    [HttpGet("api/v1/credentials/requests")]
    public async Task<ActionResult<object>> ListRequests(CancellationToken ct)
    {
        var requests = await service.ListRequestsAsync(ct);

        if (!ControllerUtil.IsPlatformAdmin(User))
        {
            var username = ControllerUtil.Username(User);
            requests = requests.Where(r => r.Username == username).ToList();
        }
        return Ok(new { requests });
    }

    [HttpPost("api/v1/credentials/requests")]
    public async Task<ActionResult<object>> CreateRequest(
        [FromBody] JsonElement body, CancellationToken ct)
    {

        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        var companyId = ControllerUtil.Guid(body, "store_id");
        if (companyId == Guid.Empty)
            throw new AppException("Campo 'store_id' é obrigatório.");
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

    [HttpPost("api/v1/credentials/requests/{id:guid}/resolve")]
    public async Task<ActionResult<object>> ResolveRequest(
        Guid id, [FromBody] JsonElement body, CancellationToken ct)
    {

        var requests = await service.ListRequestsAsync(ct);
        var request = requests.FirstOrDefault(r => r.Id == id);
        if (request is null)
            throw new AppException("Solicitação não encontrada.", "not_found", 404);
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
