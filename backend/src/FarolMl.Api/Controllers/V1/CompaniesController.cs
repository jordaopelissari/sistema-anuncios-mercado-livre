using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using FarolMl.Domain;
using FarolMl.Api.Filters;
using FarolMl.Api.Middlewares;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Controllers.V1;

[ApiController]
[Route("api/v1/companies")]
public sealed class CompaniesController(
    ICompanyService service, IBffSessionStore sessions,
    IManagerAccessLinkService accessLinks) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<object>> List(CancellationToken ct)
    {
        var companies = await service.ListAsync(ct);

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

    [HttpPost]
    public async Task<ActionResult<CreateCompanyResponseDto>> Create(
        [FromBody] CreateCompanyRequestDto dto, CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        return await service.CreateAsync(dto, ct);
    }

    [HttpGet("{id:guid}/banner")]
    public async Task<ActionResult<object>> GetBanner(Guid id, CancellationToken ct)
    {
        var banner = await service.GetBannerAsync(id, ct);
        return Ok(new { banner });
    }

    [HttpPut("{id:guid}/banner")]
    public async Task<ActionResult<object>> UpdateBanner(
        Guid id, [FromBody] UpdateBannerDto dto, CancellationToken ct)
    {
        await service.UpdateBannerAsync(id, dto, ct);
        return Ok(new { ok = true });
    }

    [HttpPost("{id:guid}/logo")]
    public async Task<ActionResult<object>> UploadLogo(
        Guid id, [FromBody] UploadLogoDto dto, CancellationToken ct)
    {
        await service.UploadLogoAsync(id, dto, ct);
        return Ok(new { ok = true });
    }

    [HttpPost("{id:guid}/manager/reset-password")]
    public async Task<ActionResult<ResetManagerPasswordResponseDto>> ResetManagerPassword(
        Guid id, CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        var result = await service.ResetManagerPasswordAsync(id, ct);
        await sessions.RevokeUserSessionsAsync(result.Username, ct);
        return result;
    }

    [HttpPost("{id:guid}/manager/access-link")]
    [RequireStepUp]
    [EnableRateLimiting(SecurityHardening.ManagerAccessLinkCreate)]
    public async Task<ActionResult<ManagerAccessLinkDto>>
        CreateManagerAccessLink(Guid id, CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        return await accessLinks.CreateAsync(
            id, ControllerUtil.Username(User), ct);
    }

    [HttpPost("{id:guid}/manager")]
    public async Task<ActionResult<SaveManagerResponseDto>> SaveManager(
        Guid id, [FromBody] JsonElement body, CancellationToken ct)
    {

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

    [HttpPost("{id:guid}/manager/replace")]
    public async Task<ActionResult<object>> ReplaceManager(
        Guid id, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        var next = ControllerUtil.Str(body, "new_manager_username");
        if (string.IsNullOrWhiteSpace(next))
            throw new AppException("Campo 'newManagerUsername' é obrigatório.");
        var (wiped, password, provisioned, removed) =
            await service.ReplaceManagerAsync(id, next, ct);
        foreach (var username in removed)
            await sessions.RevokeUserSessionsAsync(username, ct);
        return Ok(new
        {
            ok = true,
            wiped_users = wiped,
            senha_gerada = password,
            keycloak_provisioned = provisioned,
        });
    }

    [HttpPatch("{id:guid}/plan")]
    public async Task<ActionResult<object>> SetPlan(
        Guid id, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        await service.SetPlanAsync(id, ControllerUtil.Str(body, "plan"), ct);
        return Ok(new { ok = true });
    }

    [HttpPatch("{id:guid}/active")]
    public async Task<ActionResult<object>> SetActive(
        Guid id, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        var active = ControllerUtil.Bool(body, "active") ?? true;
        var removeLink = !active
            && (ControllerUtil.Bool(
                body, "remove_mercado_livre_link") ?? false);
        var revoked = await service.SetActiveAsync(
            id, active, ControllerUtil.Str(body, "reason"),
            removeLink, ct);
        foreach (var username in revoked)
            await sessions.RevokeUserSessionsAsync(username, ct);
        return Ok(new { ok = true, ml_link_removed = removeLink });
    }

    [HttpPatch("{id:guid}/manager/access")]
    public async Task<ActionResult<object>> SetManagerDisabled(
        Guid id, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        var disabled = ControllerUtil.Bool(body, "disabled") ?? false;
        var manager = await service.SetManagerDisabledAsync(
            id, disabled, ct);
        if (disabled)
            await sessions.RevokeUserSessionsAsync(manager, ct);
        return Ok(new { ok = true });
    }
}
