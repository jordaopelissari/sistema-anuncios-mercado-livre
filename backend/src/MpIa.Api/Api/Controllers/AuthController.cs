using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MpIa.Repository;
using MpIa.Service;

namespace MpIa.Api.Api.Controllers;

/// <summary>
/// Auth: quem é o usuário da chamada (o token do Keycloak) e o login
/// legado (desligado por padrão).
///
/// O login PRINCIPAL não passa por aqui: o front redireciona para a
/// página do Keycloak (realm MP-IA) e volta com o código; o token vem do
/// Keycloak. GET /api/auth/me lê o usuário do Bearer <redacted> GET
/// /api/auth/login só existe com Auth:LegacyLogin:Enabled = true (dev).
/// </summary>
[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    IUsuarioRepository usuarios,
    TokenService tokens,
    IConfiguration config) : ControllerBase
{
    private readonly IUsuarioRepository _usuarios = usuarios;

    [HttpGet("me")]
    public ActionResult<MeDto> Me()
    {
        var username = User.FindFirst("preferred_username")?.Value
            ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.Identity?.Name;
        if (username is null) return Unauthorized();
        var papel = User.FindFirst("papel")?.Value
            ?? (User.IsInRole("admin") ? "admin" : "comum");
        return new MeDto(
            username,
            papel,
            User.FindFirst("loja")?.Value,
            User.FindFirst("email")?.Value ?? User.FindFirst(ClaimTypes.Email)?.Value);
    }

    /// <summary>
    /// Login legado por senha (hash na tabela credenciais). DESLIGADO por
    /// padrão — ligue só em dev sem Keycloak (Auth:LegacyLogin:Enabled).
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<ActionResult<LegacyLoginResponseDto>> Login(
        [FromBody] LegacyLoginDto dto, CancellationToken ct)
    {
        if (!config.GetValue("Auth:LegacyLogin:Enabled", false))
            return StatusCode(StatusCodes.Status410Gone, new
            {
                error = "Login por senha desligado: entre pela página do Keycloak.",
            });
        var username = dto.Username.Trim().ToLowerInvariant();
        var cred = await _usuarios.ObterCredencialAsync(username, ct);
        if (cred is null || !SenhaService.Confere(dto.Password, cred.SenhaHash))
            return Ok(new LegacyLoginResponseDto(false, null, null, null));
        return Ok(new LegacyLoginResponseDto(
            true, username, cred.Papel, tokens.Emitir(username, cred.Papel)));
    }
}
