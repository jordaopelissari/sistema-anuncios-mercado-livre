using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FarolMl.Api.Controllers.V1;

[ApiController]
[AllowAnonymous]
public sealed class RootController(
    IConfiguration config, IWebHostEnvironment environment) : ControllerBase
{
    [HttpGet("/")]
    public IActionResult Get()
    {
        var exposeSwagger = environment.IsDevelopment()
            || config.GetValue("Security:ExposeSwagger", false);
        if (exposeSwagger) return Redirect("/swagger");
        return Ok(new { ok = true, service = "farolml-api" });
    }

    [HttpGet("/debug-sentry")]
    public IActionResult DebugSentry()
    {
        if (!environment.IsDevelopment()) return NotFound();
        throw new InvalidOperationException(
            "FarolML backend Sentry test error");
    }
}
