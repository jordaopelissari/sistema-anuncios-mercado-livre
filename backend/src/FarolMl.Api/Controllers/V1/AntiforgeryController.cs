using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using FarolMl.Api.Responses;
using FarolMl.Api.Middlewares;

namespace FarolMl.Api.Controllers.V1;

[ApiController]
public sealed class AntiforgeryController(IAntiforgery antiforgery)
    : ControllerBase
{
    [HttpGet("api/v1/antiforgery/token")]
    [HttpGet("antiforgery/token")]
    [AllowAnonymous]
    [EnableRateLimiting(SecurityHardening.PublicRead)]
    public ActionResult<AntiforgeryTokenResponse> Token()
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);
        return new AntiforgeryTokenResponse(tokens.RequestToken ?? "");
    }

    [HttpPost("api/v1/antiforgery/validate")]
    [HttpPost("antiforgery/validate")]
    [Authorize]
    public ActionResult<OkResponse> Validate() => new OkResponse(true);
}
