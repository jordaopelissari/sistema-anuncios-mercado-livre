using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;

namespace MpIa.Api;

/// <summary>
/// Maps the Keycloak claims to what the panel uses:
/// - <c>realm_access.roles</c> (JSON) → <see cref="ClaimTypes.Role"/> +
///   the <c>papel</c> claim ("admin" when the realm has the admin role,
///   otherwise "comum").
/// - <c>preferred_username</c>, <c>email</c> and <c>loja</c> (user
///   attribute, via the mpia-front client mapper) already come in the
///   token and pass through; here we only guarantee the role.
/// </summary>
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
                // Token without realm_access (e.g.: the dev legacy JWT): nothing to map.
            }
        }
        return Task.FromResult(principal);
    }
}
