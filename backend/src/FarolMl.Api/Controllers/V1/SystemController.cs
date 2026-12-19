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
public sealed class SystemController(ISystemService service) : ControllerBase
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

    [HttpGet("counts")]
    public async Task<ActionResult<CountsDto>> Counts(CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        return await service.GetCountsAsync(ct);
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
