using FarolMl.Api.Extensions;
using FarolMl.Api.Responses;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Middlewares;

public sealed class BffSessionReuseMiddleware(
    RequestDelegate next,
    IConfiguration config,
    ILogger<BffSessionReuseMiddleware> log)
{
    public async Task InvokeAsync(
        HttpContext http, IBffSessionStore sessions)
    {
        var cookieName = AuthenticationExtensions.CookieName(config);
        var sessionKey = BffSessionKeyResolver.Resolve(http, config);
        if (sessionKey.Length > 0
            && http.Request.Path.StartsWithSegments("/api"))
        {
            var reuse = await sessions.CheckReuseAsync(
                sessionKey, http.RequestAborted);
            if (reuse is not null)
            {
                var grace = config.GetValue(
                    "Auth:Bff:ReuseGraceSeconds", 60);
                var age = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                    - reuse.RevokedAtUnix;
                if (age > grace && reuse.Username.Length > 0)
                {
                    log.LogWarning(
                        "Reutilização de sessão revogada detectada; " +
                        "revogando sessões do usuário.");
                    await sessions.RevokeUserSessionsAsync(
                        reuse.Username, http.RequestAborted);
                }
                if (age > grace
                    && http.Request.Path != "/api/v1/auth/callback")
                {
                    http.Response.Cookies.Delete(cookieName, new CookieOptions
                    {
                        HttpOnly = true,
                        SameSite = SameSiteMode.Lax,
                        Secure = AuthenticationExtensions.CookieSecure(config)
                            == CookieSecurePolicy.Always,
                        Path = "/",
                        IsEssential = true,
                    });
                }
                if (age > grace
                    && http.Request.Path != "/api/v1/auth/session"
                    && http.Request.Path != "/api/v1/auth/login")
                {
                    http.Response.StatusCode =
                        StatusCodes.Status401Unauthorized;
                    http.Response.ContentType =
                        "application/json; charset=utf-8";
                    await http.Response.WriteAsJsonAsync(ApiResult.Fail(
                        "session_reuse_detected",
                        "Sessão encerrada por segurança. " +
                        "Faça login de novo.",
                        ApiEnvelopeMiddleware.CorrelationId(http)));
                    return;
                }
            }
        }
        await next(http);
    }
}
