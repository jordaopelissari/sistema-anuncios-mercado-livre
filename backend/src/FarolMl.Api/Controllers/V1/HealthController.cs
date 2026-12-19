using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using FarolMl.Api.Responses;
using FarolMl.Api.Middlewares;

namespace FarolMl.Api.Controllers.V1;

[ApiController]
[AllowAnonymous]
[EnableRateLimiting(SecurityHardening.PublicRead)]
public sealed class HealthController : ControllerBase
{
    [HttpGet("api/v1/health")]
    [HttpGet("health")]
    public ActionResult<HealthResponse> Get() => new HealthResponse(true);
}
