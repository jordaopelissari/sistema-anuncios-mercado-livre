using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;

namespace FarolMl.Api.Middlewares;

public sealed class KeycloakClaimsTransformation : IClaimsTransformation
{
    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity is not ClaimsIdentity identity) return Task.FromResult(principal);
        var realmAccess = principal.FindFirst("realm_access")?.Value;
        if (realmAccess is not null)
        {
            try
            {
                var roles = JsonDocument.Parse(realmAccess)
                    .RootElement.GetProperty("roles")
                    .EnumerateArray()
                    .Select(r => r.GetString())
                    .OfType<string>()
                    .ToList();
                foreach (var role in roles)
                    identity.AddClaim(new Claim(ClaimTypes.Role, role));
                var papel = roles.Contains("admin") ? "admin" : "comum";
                if (principal.FindFirst("papel") is null)
                    identity.AddClaim(new Claim("papel", papel));
            }
            catch (JsonException)
            {

            }
        }
        return Task.FromResult(principal);
    }
}
