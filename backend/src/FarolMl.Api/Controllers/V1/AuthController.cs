using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using FarolMl.Domain;
using FarolMl.Api.Middlewares;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Controllers.V1;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(
    IAuthService auth,
    ITurnstileValidator turnstile,
    IConfiguration config) : ControllerBase
{

    [HttpGet("me")]
    public ActionResult<MeDto> Me()
    {
        var username = User.FindFirst("preferred_username")?.Value
            ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.Identity?.Name;
        if (username is null) return Unauthorized();
        var role = User.FindFirst("papel")?.Value
            ?? (User.IsInRole("admin") ? "admin" : "comum");
        return new MeDto(
            username,
            role,
            Guid.TryParse(
                User.FindFirst("store_id")?.Value
                    ?? User.FindFirst("loja")?.Value,
                out var storeId) && storeId != Guid.Empty
                ? storeId : null,
            User.FindFirst("email")?.Value ?? User.FindFirst(ClaimTypes.Email)?.Value ?? "",
            FirstName(username));
    }

    private string FirstName(string username)
    {
        var givenName = User.FindFirst("given_name")?.Value?.Trim();
        if (!string.IsNullOrEmpty(givenName))
            return Limit(givenName.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0]);
        var fullName = User.FindFirst("name")?.Value?.Trim();
        if (!string.IsNullOrEmpty(fullName))
            return Limit(fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0]);
        return Limit(username);
    }

    private static string Limit(string value) =>
        value.Length <= 20 ? value : value[..20].TrimEnd();

    [HttpPost("login")]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    [EnableRateLimiting(SecurityHardening.LegacyLogin)]
    [RequestSizeLimit(8 * 1024)]
    public async Task<ActionResult<LegacyLoginResponseDto>> Login(
        [FromBody] LegacyLoginDto dto, CancellationToken ct)
    {
        var ip = SecurityHardening.ClientIp(HttpContext, config);
        var captcha = Request.Headers["X-Turnstile-Token"].ToString();
        if (!await turnstile.ValidateAsync(captcha, ip, ct))
            return BadRequest(new
            {
                error = "Confirme que você não é um robô e tente de novo.",
            });
        var result = await auth.LegacyLoginAsync(
            dto.Username, dto.Password, ct);
        if (result is null)
            return StatusCode(StatusCodes.Status410Gone, new
            {
                error = "Login por senha desligado: entre pela página do Keycloak.",
            });
        return Ok(result);
    }
}
