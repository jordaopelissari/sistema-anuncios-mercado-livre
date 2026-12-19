using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;

namespace FarolMl.Api.Extensions;

public static class BffSessionKeyResolver
{
    private const string SessionIdClaim =
        "Microsoft.AspNetCore.Authentication.Cookies-SessionId";

    public static string Protect(HttpContext http, string sessionKey)
    {
        var provider = http.RequestServices
            .GetRequiredService<IDataProtectionProvider>();
        var protector = provider.CreateProtector(
            "Microsoft.AspNetCore.Authentication.Cookies." +
            "CookieAuthenticationMiddleware",
            AuthenticationExtensions.CookieScheme,
            "v2");
        var identity = new ClaimsIdentity(
            [new Claim(SessionIdClaim, sessionKey)],
            AuthenticationExtensions.CookieScheme);
        var ticket = new AuthenticationTicket(
            new ClaimsPrincipal(identity),
            AuthenticationExtensions.CookieScheme);
        return new TicketDataFormat(protector).Protect(ticket);
    }

    public static string Resolve(HttpContext http, IConfiguration config)
    {
        var cookie = http.Request
            .Cookies[AuthenticationExtensions.CookieName(config)] ?? "";
        if (cookie.Length == 0) return "";
        try
        {
            var provider = http.RequestServices
                .GetRequiredService<IDataProtectionProvider>();
            var protector = provider.CreateProtector(
                "Microsoft.AspNetCore.Authentication.Cookies." +
                "CookieAuthenticationMiddleware",
                AuthenticationExtensions.CookieScheme,
                "v2");
            var ticket = new TicketDataFormat(protector).Unprotect(cookie);
            return ticket?.Principal.FindFirst(SessionIdClaim)?.Value ?? "";
        }
        catch
        {
            return "";
        }
    }
}
