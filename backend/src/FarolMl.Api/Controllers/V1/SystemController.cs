using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using FarolMl.Domain;
using FarolMl.Api.Filters;
using FarolMl.Api.Middlewares;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Controllers.V1;

[ApiController]
[Route("api/v1/system")]
public sealed class SystemController(
    ISystemService service,
    IMercadoLivreTestUserService testUsers) : ControllerBase
{

    [HttpGet("integration")]
    public ActionResult<IntegrationDto> Integration()
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        return service.GetIntegration();
    }

    [HttpGet("status")]
    public async Task<ActionResult<StatusResponseDto>> Status(CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        return await service.GetStatusAsync(ct);
    }

    [HttpGet("outbox")]
    public async Task<ActionResult<IReadOnlyList<OutboxCommandStatusDto>>>
        Outbox(CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        return Ok(await service.GetOutboxAsync(ct));
    }

    [HttpGet("counts")]
    public async Task<ActionResult<CountsDto>> Counts(CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        return await service.GetCountsAsync(ct);
    }

    [HttpPost("mercado-livre/test-users/{role}")]
    [RequireStepUp]
    [EnableRateLimiting(SecurityHardening.MlTestUserCreate)]
    public async Task<ActionResult<MercadoLivreTestUserDto>>
        CreateMercadoLivreTestUser(string role, CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        return await testUsers.CreateAsync(role, ct);
    }

    [HttpPost("mercado-livre/test-users/balance")]
    [RequireStepUp]
    [EnableRateLimiting(SecurityHardening.MlTestUserCreate)]
    public async Task<ActionResult<AddMercadoLivreTestUserBalanceDto>>
        AddMercadoLivreTestUserBalance(
            [FromBody] AddMercadoLivreTestUserBalanceDto dto,
            CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        return await testUsers.AddBalanceAsync(dto, ct);
    }

    [HttpGet("seed-platform")]
    [SeedOnly]
    public async Task<ActionResult<object>> SeedPlatform(CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        var (companies, users, ads) = await service.SeedPlatformAsync(ct);
        return Ok(new { stores = companies, users, ads });
    }
}
