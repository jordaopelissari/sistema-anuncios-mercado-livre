using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using FarolMl.Api.Middlewares;

namespace FarolMl.Api.Extensions;

public static class AuthenticationExtensions
{
    public static IServiceCollection AddFarolMlAuthentication(
        this IServiceCollection services, IConfiguration config)
    {
        services.AddAuthentication("Bearer")
            .AddPolicyScheme("Bearer", "Bearer (Keycloak ou legado dev)", o =>
            {
                o.ForwardDefaultSelector = http =>
                {
                    var token = http.Request.Headers.Authorization.ToString()
                        .Replace("Bearer ", "",
                            StringComparison.OrdinalIgnoreCase).Trim();
                    try
                    {
                        var jwt = new System.IdentityModel.Tokens.Jwt
                            .JwtSecurityTokenHandler().ReadJwtToken(token);
                        return jwt.Issuer == "mpia-dev"
                            ? JwtBearerDefaults.AuthenticationScheme + "Dev"
                            : JwtBearerDefaults.AuthenticationScheme + "Kc";
                    }
                    catch
                    {
                        return JwtBearerDefaults.AuthenticationScheme + "Dev";
                    }
                };
            })
            .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme + "Dev", o =>
            {
                var key = config["Auth:DevSigningKey"]
                    ?? "dev-only-troque-esta-chave-em-producao-0123456789";
                o.Events = JwtBearerEnvelopeEvents.Create();
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = "mpia-dev",
                    ValidateAudience = true,
                    ValidAudience = "mpia-front",
                    ValidateLifetime = true,
                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(key)),
                };
            })
            .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme + "Kc", o =>
            {
                o.Authority = config["Auth:Keycloak:Authority"];
                o.Audience = config["Auth:Keycloak:Audience"];
                o.RequireHttpsMetadata = false;
                o.Events = JwtBearerEnvelopeEvents.Create();
                var authority = config["Auth:Keycloak:Authority"]
                    ?? "http://localhost:8080/realms/MP-IA";
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuers =
                    [
                        authority,
                        authority.Replace("keycloak:8080", "localhost:8080"),
                        authority.Replace("localhost:8080", "keycloak:8080"),
                    ],
                    ValidateAudience = false,
                };
            });
        services.AddScoped<IClaimsTransformation,
            KeycloakClaimsTransformation>();
        services.AddAuthorization(o =>
        {
            var requireAuthentication = config.GetValue(
                "Auth:RequireAuthentication",
                config.GetValue("Auth:ExigirAutenticacao", true));
            o.FallbackPolicy = requireAuthentication
                ? new AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser().Build()
                : null;
        });
        return services;
    }
}
