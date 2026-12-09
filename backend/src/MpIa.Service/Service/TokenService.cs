using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Extensions.Configuration;

namespace MpIa.Service;

/// <summary>
/// Emite e valida o JWT da sessão do login LEGADO (Auth:LegacyLogin).
///
/// DESLIGADO por padrão: o login principal é o Keycloak (realm MP-IA) e
/// esta classe só existe para desenvolvimento sem Keycloak — quando
/// <c>Auth:LegacyLogin:Enabled = true</c>, o endpoint POST /api/auth/login
/// confere a senha contra o hash da tabela credenciais e emite este JWT
/// (HS256, Auth:DevSigningKey). Nunca ligue em produção.
/// </summary>
public class TokenService(IConfiguration config)
{
    private string Chave => config["Auth:DevSigningKey"]
        ?? "dev-only-troque-esta-chave-em-producao-0123456789";

    public string Emitir(string username, string papel)
    {
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, username),
            new Claim("preferred_username", username),
            new Claim("papel", papel),
            new Claim(ClaimTypes.Role, papel),
        };
        var cred = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Chave)),
            SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: "mpia-dev",
            audience: "mpia-front",
            claims: claims,
            expires: DateTime.UtcNow.AddHours(12),
            signingCredentials: cred);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public TokenValidationParameters ParametrosValidacaoDev() => new()
    {
        ValidateIssuer = true,
        ValidIssuer = "mpia-dev",
        ValidateAudience = true,
        ValidAudience = "mpia-front",
        ValidateLifetime = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Chave)),
    };
}
