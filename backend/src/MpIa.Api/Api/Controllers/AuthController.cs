using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MpIa.Domain;
using MpIa.Service;

namespace MpIa.Api.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    IUserRepository users,
    TokenService tokens,
    ITurnstileValidator turnstile,
    IConfiguration config) : ControllerBase
{
    private readonly IUserRepository _users = users;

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
            User.FindFirst("loja")?.Value ?? "",
            User.FindFirst("email")?.Value ?? User.FindFirst(ClaimTypes.Email)?.Value ?? "");
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    [EnableRateLimiting(SecurityHardening.LegacyLogin)]
    [RequestSizeLimit(8 * 1024)]
    public async Task<ActionResult<LegacyLoginResponseDto>> Login(
        [FromBody] LegacyLoginDto dto, CancellationToken ct)
    {
        if (!config.GetValue("Auth:LegacyLogin:Enabled", false))
            return StatusCode(StatusCodes.Status410Gone, new
            {
                error = "Login por senha desligado: entre pela página do Keycloak.",
            });

        var ip = SecurityHardening.ClientIp(HttpContext, config);
        var captcha = Request.Headers["X-Turnstile-Token"].ToString();
        if (!await turnstile.ValidateAsync(captcha, ip, ct))
            return BadRequest(new
            {
                error = "Confirme que você não é um robô e tente de novo.",
            });
        var username = dto.Username.Trim().ToLowerInvariant();
        var cred = await _users.GetCredentialAsync(username, ct);
        if (cred is null || !PasswordService.Verify(dto.Password, cred.PasswordHash))
            return Ok(new LegacyLoginResponseDto(false, "", "", ""));
        return Ok(new LegacyLoginResponseDto(
            true, username, cred.Role, tokens.Issue(username, cred.Role)));
    }
}
