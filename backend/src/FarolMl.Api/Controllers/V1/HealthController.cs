using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using FarolMl.Api.Responses;
using FarolMl.Api.Middlewares;

namespace FarolMl.Api.Controllers.V1;

[ApiController]
[AllowAnonymous]
[EnableRateLimiting(SecurityHardening.Health)]
public sealed class HealthController(IConfiguration config) : ControllerBase
{
    [HttpGet("api/v1/health")]
    [HttpGet("health")]
    public ActionResult<HealthResponse> Get() => new HealthResponse(
        true,
        config.GetValue("MercadoLivre:UseLocalIntegration", true)
            ? "mock" : "real",
        config["Build:Sha"] ?? "dev");
}
