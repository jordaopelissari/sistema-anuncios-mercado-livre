using System.IdentityModel.Tokens.Jwt;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.ExternalServices;

public sealed class KeycloakBffService(
    IHttpClientFactory httpFactory, IConfiguration config)
    : IKeycloakBffService
{
    private static readonly SemaphoreSlim MetadataLock = new(1, 1);
    private static OpenIdConnectConfiguration? metadata;
    private static DateTimeOffset metadataExpiresAt = DateTimeOffset.MinValue;

    private string Authority =>
        (config["Auth:Bff:Authority"]
            ?? config["Auth:Keycloak:Authority"]
            ?? "http://localhost:8080/realms/MP-IA").TrimEnd('/');

    private string PublicAuthority =>
        (config["Auth:Bff:PublicAuthority"] ?? Authority).TrimEnd('/');

    private string ClientId =>
        config["Auth:Bff:ClientId"] ?? "mpia-bff";

    private string ClientSecret =>
        config["Auth:Bff:ClientSecret"] ?? string.Empty;

    public async Task<BffTokensDto?> RefreshAsync(
        string refreshToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken)
            || string.IsNullOrWhiteSpace(ClientSecret))
            return null;
        var http = httpFactory.CreateClient("keycloak-bff");
        using var response = await http.PostAsync(
            $"{Authority}/protocol/openid-connect/token",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["client_id"] = ClientId,
                ["client_secret"] = ClientSecret,
                ["refresh_token"] = refreshToken,
            }), ct);
        if (!response.IsSuccessStatusCode) return null;
        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(ct));
        var root = document.RootElement;
        var accessToken = Text(root, "access_token");
        var newRefreshToken = Text(root, "refresh_token");
        if (accessToken.Length == 0 || newRefreshToken.Length == 0)
            return null;
        return new BffTokensDto(
            accessToken,
            newRefreshToken,
            Text(root, "id_token"),
            root.TryGetProperty("expires_in", out var expires)
                && expires.TryGetInt32(out var seconds) ? seconds : 300);
    }

    public async Task<bool> RevokeRefreshTokenAsync(
        string refreshToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken)
            || string.IsNullOrWhiteSpace(ClientSecret))
            return false;
        try
        {
            var http = httpFactory.CreateClient("keycloak-bff");
            using var response = await http.PostAsync(
                $"{Authority}/protocol/openid-connect/revoke",
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["client_id"] = ClientId,
                    ["client_secret"] = ClientSecret,
                    ["token"] = refreshToken,
                    ["token_type_hint"] = "refresh_token",
                }), ct);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    public string BuildLogoutUrl(
        string idToken, string postLogoutRedirectUri, string theme)
    {
        var query = new List<string>
        {
            "client_id=" + Uri.EscapeDataString(ClientId),
            "post_logout_redirect_uri="
                + Uri.EscapeDataString(postLogoutRedirectUri),
        };
        if (!string.IsNullOrWhiteSpace(idToken))
            query.Add("id_token_hint=" + Uri.EscapeDataString(idToken));
        if (theme is "claro" or "escuro")
            query.Add("farolml_theme=" + theme);
        return PublicAuthority
            + "/protocol/openid-connect/logout?"
            + string.Join("&", query);
    }

    public async Task<LogoutTokenDto?> ValidateLogoutTokenAsync(
        string logoutToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(logoutToken)) return null;
        var configuration = await MetadataAsync(ct);
        if (configuration is null) return null;
        var handler = new JwtSecurityTokenHandler();
        try
        {
            handler.ValidateToken(logoutToken, new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuers = IssuerVariants(),
                ValidateAudience = true,
                ValidAudience = ClientId,
                ValidateLifetime = true,
                RequireExpirationTime = true,
                IssuerSigningKeys = configuration.SigningKeys,
                ClockSkew = TimeSpan.FromSeconds(30),
            }, out var validated);
            if (validated is not JwtSecurityToken jwt) return null;
            if (jwt.Claims.Any(c => c.Type == "nonce")) return null;
            var events = jwt.Claims
                .FirstOrDefault(c => c.Type == "events")?.Value
                ?? string.Empty;
            if (!events.Contains(
                    "http://schemas.openid.net/event/backchannel-logout",
                    StringComparison.Ordinal))
                return null;
            return new LogoutTokenDto(
                Claim(jwt, "sub"),
                Claim(jwt, "sid"),
                Claim(jwt, "preferred_username"));
        }
        catch (Exception ex) when (
            ex is SecurityTokenException or ArgumentException)
        {
            return null;
        }
    }

    private string[] IssuerVariants() =>
    [
        Authority,
        PublicAuthority,
        Authority.Replace("keycloak:8080", "localhost:8080"),
        Authority.Replace("localhost:8080", "keycloak:8080"),
    ];

    private async Task<OpenIdConnectConfiguration?> MetadataAsync(
        CancellationToken ct)
    {
        if (metadata is not null && metadataExpiresAt > DateTimeOffset.UtcNow)
            return metadata;
        await MetadataLock.WaitAsync(ct);
        try
        {
            if (metadata is not null
                && metadataExpiresAt > DateTimeOffset.UtcNow)
                return metadata;
            var requireHttps = Authority.StartsWith(
                "https://", StringComparison.OrdinalIgnoreCase);
            var documentRetriever = new HttpDocumentRetriever
            {
                RequireHttps = requireHttps,
            };
            metadata = await OpenIdConnectConfigurationRetriever.GetAsync(
                Authority + "/.well-known/openid-configuration",
                documentRetriever, ct);
            metadataExpiresAt = DateTimeOffset.UtcNow.AddHours(6);
            return metadata;
        }
        catch (Exception ex) when (
            ex is HttpRequestException or InvalidOperationException)
        {
            return null;
        }
        finally
        {
            MetadataLock.Release();
        }
    }

    private static string Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    private static string Claim(JwtSecurityToken jwt, string type) =>
        jwt.Claims.FirstOrDefault(c => c.Type == type)?.Value
        ?? string.Empty;
}
