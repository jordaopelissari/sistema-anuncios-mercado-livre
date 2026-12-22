using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using FarolMl.Domain;
using FarolMl.Api.Extensions;
using FarolMl.Api.Filters;
using FarolMl.Api.Middlewares;
using FarolMl.Api.Responses;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Controllers.V1;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(
    IAuthService auth,
    ITurnstileValidator turnstile,
    IKeycloakBffService bff,
    IBffSessionStore sessions,
    IKeycloakProvisioningService provisioning,
    IManagerAccessLinkService accessLinks,
    IConfiguration config) : ControllerBase
{
    [HttpGet("login")]
    [AllowAnonymous]
    [EnableRateLimiting(SecurityHardening.PublicRead)]
    public IActionResult Login(
        [FromQuery(Name = "return_url")] string returnUrl = "",
        [FromQuery(Name = "identity_provider")] string identityProvider = "",
        [FromQuery(Name = "login_hint")] string loginHint = "",
        [FromQuery] string theme = "",
        [FromQuery] string action = "")
    {
        var properties = new AuthenticationProperties
        {
            RedirectUri = SafeReturnUrl(returnUrl),
        };
        if (theme is "claro" or "escuro")
            properties.Items["farolml_theme"] = theme;
        if (!string.IsNullOrWhiteSpace(identityProvider))
            properties.Items["kc_idp_hint"] = identityProvider.Trim();
        if (!string.IsNullOrWhiteSpace(loginHint))
            properties.Items["login_hint"] = loginHint.Trim();
        if (action is "CONFIGURE_TOTP" or "UPDATE_PASSWORD")
            properties.Items["kc_action"] = action;
        return Challenge(properties,
            AuthenticationExtensions.OpenIdConnectScheme);
    }

    [HttpPost("access-link")]
    [AllowAnonymous]
    [EnableRateLimiting(SecurityHardening.ManagerAccessLinkConsume)]
    [RequestSizeLimit(4 * 1024)]
    public async Task<ActionResult<ManagerAccessSessionDto>>
        AccessLink(
            [FromBody] ConsumeManagerAccessLinkDto dto,
            CancellationToken ct)
    {
        var session = await accessLinks.ConsumeAsync(dto.Token, ct);
        await AuthenticationExtensions.SignInAccessLinkAsync(
            HttpContext, config, session);
        return session;
    }

    [HttpGet("session")]
    [AllowAnonymous]
    [EnableRateLimiting(SecurityHardening.PublicRead)]
    public ActionResult<SessionStatusDto> Session()
    {
        var me = CurrentMe();
        var risk = User.FindFirst("device_risk")?.Value ?? "normal";
        return new SessionStatusDto(
            me is not null, me, risk, risk == "elevated");
    }

    [HttpGet("step-up")]
    [Authorize]
    public IActionResult StepUp(
        [FromQuery(Name = "return_url")] string returnUrl = "",
        [FromQuery] string theme = "")
    {
        var properties = new AuthenticationProperties
        {
            RedirectUri = SafeReturnUrl(returnUrl),
        };
        properties.Items["step_up"] = "true";
        var username = CurrentMe()?.Username ?? "";
        if (username.Length > 0)
            properties.Items["login_hint"] = username;
        if (theme is "claro" or "escuro")
            properties.Items["farolml_theme"] = theme;
        return Challenge(properties,
            AuthenticationExtensions.OpenIdConnectScheme);
    }

    [HttpGet("me")]
    public ActionResult<MeDto> Me()
    {
        var me = CurrentMe();
        if (me is null) return Unauthorized();
        return me;
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<ActionResult<LogoutResponseDto>> Logout(
        [FromQuery] string theme = "", CancellationToken ct = default)
    {
        if (User.FindFirst("access_link")?.Value == "true")
        {
            await HttpContext.SignOutAsync(
                AuthenticationExtensions.CookieScheme);
            return new LogoutResponseDto(
                AuthenticationExtensions.FrontendUrl(config));
        }
        var idToken = await HttpContext.GetTokenAsync("id_token") ?? "";
        var refreshToken =
            await HttpContext.GetTokenAsync("refresh_token") ?? "";
        if (refreshToken.Length > 0)
            await bff.RevokeRefreshTokenAsync(refreshToken, ct);
        await HttpContext.SignOutAsync(
            AuthenticationExtensions.CookieScheme);
        var frontend = AuthenticationExtensions.FrontendUrl(config);
        return new LogoutResponseDto(
            bff.BuildLogoutUrl(idToken, frontend, theme));
    }

    [HttpPost("sessions/revoke")]
    [Authorize]
    [RequireStepUp]
    public async Task<ActionResult<OkResponse>> RevokeSessions(
        [FromBody] RevokeSessionsDto dto, CancellationToken ct)
    {
        var username = dto.Username.Trim();
        var current = CurrentMe()?.Username ?? "";
        var isAdmin = User.IsInRole("admin")
            || User.FindFirst("papel")?.Value == "admin";
        if (username.Length == 0
            || (!isAdmin && !string.Equals(
                username, current, StringComparison.OrdinalIgnoreCase)))
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                error = "Você não tem acesso a esta função.",
                code = "forbidden",
            });
        await sessions.RevokeUserSessionsAsync(username, ct);
        await provisioning.RevokeUserSessionsAsync(username, ct);
        if (string.Equals(
                username, current, StringComparison.OrdinalIgnoreCase))
            await HttpContext.SignOutAsync(
                AuthenticationExtensions.CookieScheme);
        return new OkResponse(true);
    }

    [HttpPost("backchannel-logout")]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    [EnableRateLimiting(SecurityHardening.PublicRead)]
    [RequestSizeLimit(16 * 1024)]
    public async Task<ActionResult<OkResponse>> BackchannelLogout(
        [FromForm(Name = "logout_token")] string logoutToken,
        CancellationToken ct)
    {
        var token = await bff.ValidateLogoutTokenAsync(logoutToken, ct);
        if (token is null)
            return BadRequest(new
            {
                error = "Token de logout inválido.",
                code = "invalid_logout_token",
            });
        if (token.SessionId.Length > 0)
            await sessions.RevokeSessionByIdAsync(token.SessionId, ct);
        else if (token.Username.Length > 0)
            await sessions.RevokeUserSessionsAsync(token.Username, ct);
        return new OkResponse(true);
    }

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

    private MeDto? CurrentMe()
    {
        if (User.Identity?.IsAuthenticated != true) return null;
        var username = User.FindFirst("preferred_username")?.Value
            ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(username)) return null;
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
            User.FindFirst("email")?.Value
                ?? User.FindFirst(ClaimTypes.Email)?.Value ?? "",
            FirstName(username));
    }

    private string SafeReturnUrl(string returnUrl)
    {
        var frontend = AuthenticationExtensions.FrontendUrl(config);
        if (string.IsNullOrWhiteSpace(returnUrl)) return frontend;
        var value = returnUrl.Trim();
        if (value.StartsWith('/') && !value.StartsWith("//"))
            return frontend.TrimEnd('/') + value;
        if (Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && Uri.TryCreate(frontend, UriKind.Absolute, out var front)
            && string.Equals(uri.Scheme, front.Scheme,
                StringComparison.OrdinalIgnoreCase)
            && string.Equals(uri.Host, front.Host,
                StringComparison.OrdinalIgnoreCase)
            && uri.Port == front.Port)
            return value;
        var origins = config.GetSection("Cors:AllowedOrigins")
            .Get<string[]>() ?? [];
        foreach (var origin in origins)
        {
            if (Uri.TryCreate(origin, UriKind.Absolute, out var allowed)
                && Uri.TryCreate(value, UriKind.Absolute, out var target)
                && string.Equals(target.Scheme, allowed.Scheme,
                    StringComparison.OrdinalIgnoreCase)
                && string.Equals(target.Host, allowed.Host,
                    StringComparison.OrdinalIgnoreCase)
                && target.Port == allowed.Port)
                return value;
        }
        return frontend;
    }

    private string FirstName(string username)
    {
        var givenName = User.FindFirst("given_name")?.Value?.Trim();
        if (!string.IsNullOrEmpty(givenName))
            return Limit(givenName.Split(
                ' ', StringSplitOptions.RemoveEmptyEntries)[0]);
        var fullName = User.FindFirst("name")?.Value?.Trim();
        if (!string.IsNullOrEmpty(fullName))
            return Limit(fullName.Split(
                ' ', StringSplitOptions.RemoveEmptyEntries)[0]);
        return Limit(username);
    }

    private static string Limit(string value) =>
        value.Length <= 20 ? value : value[..20].TrimEnd();
}
