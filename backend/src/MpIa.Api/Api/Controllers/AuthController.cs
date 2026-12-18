using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MpIa.Domain;
using MpIa.Service;

namespace MpIa.Api.Api.Controllers;

/// <summary>
/// Auth: who the caller is (the Keycloak token) and the legacy login
/// (switched off by default).
///
/// The MAIN login does not go through here: the front redirects to the
/// Keycloak page (realm MP-IA) and comes back with the code; the token
/// comes from Keycloak. GET /api/auth/me reads the user from the Bearer <redacted> GET
/// /api/auth/login only exists with Auth:LegacyLogin:Enabled = true (dev).
/// </summary>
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

    /// <summary>
    /// Legacy password login (hash in the credentials table). OFF by
    /// default — only enable in dev without Keycloak (Auth:LegacyLogin:Enabled).
    /// </summary>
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
        // Same captcha as the signup when configured: the token
        // travels in a header so the login DTO stays untouched.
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
