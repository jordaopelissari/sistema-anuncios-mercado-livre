using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace MpIa.Api.Services;

/// <summary>
/// Emite e valida o JWT da sessão no modo Dev (Auth:Mode = "Dev").
/// É um JWT comum (HS256) assinado com Auth:DevSigningKey — o front guarda
/// o token da sessão e o manda como Bearer em toda chamada, igual ao mock.
///
/// No modo Keycloak (Auth:Mode = "Keycloak") quem emite é o Keycloak
/// (realm MP-IA) e esta API só VALIDA — ver Program.cs.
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
