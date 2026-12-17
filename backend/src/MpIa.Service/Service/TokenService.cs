using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Extensions.Configuration;

namespace MpIa.Service;

/// <summary>
/// Issues and validates the JWT of the LEGACY login session (Auth:LegacyLogin).
///
/// OFF by default: the main login is Keycloak (realm MP-IA) and this class
/// only exists for development without Keycloak — when
/// <c>Auth:LegacyLogin:Enabled = true</c>, the POST /api/auth/login
/// endpoint checks the password against the hash in the credentials table
/// and issues this JWT (HS256, Auth:DevSigningKey). Never enable it in
/// production.
/// </summary>
public class TokenService(IConfiguration config)
{
    private string Key => config["Auth:DevSigningKey"]
        ?? "dev-only-troque-esta-chave-em-producao-0123456789";

    public string Issue(string username, string role)
    {
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, username),
            new Claim("preferred_username", username),
            new Claim("papel", role),
            new Claim(ClaimTypes.Role, role),
        };
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)),
            SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: "mpia-dev",
            audience: "mpia-front",
            claims: claims,
            expires: DateTime.UtcNow.AddHours(12),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public TokenValidationParameters DevValidationParameters() => new()
    {
        ValidateIssuer = true,
        ValidIssuer = "mpia-dev",
        ValidateAudience = true,
        ValidAudience = "mpia-front",
        ValidateLifetime = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)),
    };
}
