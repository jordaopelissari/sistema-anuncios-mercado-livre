using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;

namespace MpIa.Api;

/// <summary>
/// Mapeia os claims do Keycloak para o que o painel usa:
/// - <c>realm_access.roles</c> (JSON) → <see cref="ClaimTypes.Role"/> +
///   claim <c>papel</c> ("admin" se o realm tem o papel admin, senão "comum").
/// - <c>preferred_username</c>, <c>email</c> e <c>loja</c> (atributo do
///   usuário, via mapper do client mpia-front) já vêm no token e passam
///   direto; aqui só garantimos o papel.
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
                    .Where(r => r is not null)
                    .ToList();
                foreach (var role in roles!)
                    identity.AddClaim(new Claim(ClaimTypes.Role, role));
                var papel = roles.Contains("admin") ? "admin" : "comum";
                if (principal.FindFirst("papel") is null)
                    identity.AddClaim(new Claim("papel", papel));
            }
            catch (JsonException)
            {
                // Token sem realm_access (ex.: o JWT legado dev): nada a mapear.
            }
        }
        return Task.FromResult(principal);
    }
}
