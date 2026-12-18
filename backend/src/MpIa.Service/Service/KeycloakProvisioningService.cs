using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace MpIa.Service;

/// <summary>
/// User provisioning in Keycloak (realm MP-IA).
///
/// When the admin registers a super user or a common user in the panel,
/// the account also needs to exist in Keycloak — it is what logs in.
/// This service creates the user there (with the generated password, the
/// realm role and the `loja` attribute), and updates the password when
/// the admin approves a change.
///
/// Authentication: uses the Keycloak admin user (master) via the
/// `admin-cli` client with the password grant
/// (Keycloak:Provisioning:AdminUsername / AdminPassword — in compose,
/// dev admin/admin). In production, swap it for a dedicated service
/// account (confidential client + client credentials) — the interface is
/// the same, only the token acquisition changes.
///
/// Off by default outside Docker (Keycloak:Provisioning:Enabled). When
/// off — or when Keycloak does not answer — creating in the panel goes
/// on (permission + credential) and the response warns
/// <c>keycloak_provisioned: false</c>: the admin then creates the user
/// in the Keycloak console with the same username/e-mail and the
/// generated password. Nothing is lost: the generated password keeps
/// working as the initial password.
/// </summary>
public sealed class KeycloakProvisioningService(
    IHttpClientFactory httpFactory, IConfiguration config,
    ILogger<KeycloakProvisioningService> log)
{
    private bool Enabled =>
        config.GetValue("Keycloak:Provisioning:Enabled", false);

    private string BaseUrl =>
        (config["Keycloak:Url"] ?? "http://localhost:8080").TrimEnd('/');

    private string Realm => config["Keycloak:Realm"] ?? "MP-IA";

    /// <summary>Creates the user in Keycloak. Empty password = Google
    /// SSO account: no password credential is set, the first Google
    /// login links to this user by the same e-mail (trustEmail on the
    /// identity provider) instead of creating a duplicate.
    /// requiredActions carries the chosen second factor
    /// (CONFIGURE_TOTP / webauthn-register) so Keycloak asks for it on
    /// the first login — chosen by the user, never forced.</summary>
    public async Task<bool> CreateUserAsync(
        string username, string email, string password, string role,
        string companyId, CancellationToken ct = default,
        string displayName = "", string[]? requiredActions = null)
    {
        if (!Enabled) return false;
        try
        {
            var admin = await GetAdminTokenAsync(ct);
            if (admin.Length == 0) return false;
            var http = httpFactory.CreateClient("keycloak-admin");
            http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", admin);

            var nameParts = displayName.Trim()
                .Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            var body = new
            {
                username,
                email,
                enabled = true,
                emailVerified = true,
                firstName = nameParts.Length > 0 ? nameParts[0] : "",
                lastName = nameParts.Length > 1 ? nameParts[1] : "",
                attributes = companyId.Length == 0
                    ? new Dictionary<string, string[]>()
                    : new Dictionary<string, string[]> { ["loja"] = [companyId] },
                requiredActions = requiredActions ?? [],
                credentials = password.Length == 0
                    ? Array.Empty<object>()
                    : new object[]
                    {
                        new { type = "password", value = password, temporary = false },
                    },
            };
            var resp = await http.PostAsJsonAsync(
                $"{BaseUrl}/admin/realms/{Realm}/users", body, ct);
            if (!resp.IsSuccessStatusCode)
            {
                log.LogWarning("Keycloak: criar usuário {Username} falhou ({Status}).",
                    username, resp.StatusCode);
                return false;
            }
            var id = await GetUserIdAsync(http, username, ct);
            if (id.Length == 0) return false;
            // Realm role: admin → "admin", everyone else → "comum". The
            // "super_usuario" role is adjusted in the Keycloak console when
            // needed — inside the tool, what counts are the permissions.
            var realmRole = role == "admin" ? "admin" : "comum";
            var roleResp = await http.GetAsync(
                $"{BaseUrl}/admin/realms/{Realm}/roles/{realmRole}", ct);
            if (!roleResp.IsSuccessStatusCode) return true; // user created; the role is left for the admin
            var roleJson = await roleResp.Content.ReadFromJsonAsync<JsonElement>(ct);
            var assign = await http.PostAsJsonAsync(
                $"{BaseUrl}/admin/realms/{Realm}/users/{id}/role-mappings/realm",
                new[] { roleJson }, ct);
            if (!assign.IsSuccessStatusCode)
                log.LogWarning("Keycloak: atribuir papel {Role} a {Username} falhou.",
                    realmRole, username);
            return true;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Keycloak: criar usuário {Username} falhou.", username);
            return false;
        }
    }

    public async Task<bool> UpdatePasswordAsync(
        string username, string newPassword, CancellationToken ct = default)
    {
        if (!Enabled) return false;
        try
        {
            var admin = await GetAdminTokenAsync(ct);
            if (admin.Length == 0) return false;
            var http = httpFactory.CreateClient("keycloak-admin");
            http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", admin);
            var id = await GetUserIdAsync(http, username, ct);
            if (id.Length == 0) return false;
            var resp = await http.PutAsJsonAsync(
                $"{BaseUrl}/admin/realms/{Realm}/users/{id}/reset-password",
                new { type = "password", value = newPassword, temporary = false }, ct);
            return resp.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Keycloak: atualizar senha de {Username} falhou.", username);
            return false;
        }
    }

    private async Task<string> GetUserIdAsync(HttpClient http, string username, CancellationToken ct)
    {
        var resp = await http.GetAsync(
            $"{BaseUrl}/admin/realms/{Realm}/users?username={Uri.EscapeDataString(username)}&exact=true", ct);
        if (!resp.IsSuccessStatusCode) return "";
        var list = await resp.Content.ReadFromJsonAsync<JsonElement>(ct);
        return list.ValueKind == JsonValueKind.Array && list.GetArrayLength() > 0
            ? list[0].GetProperty("id").GetString() ?? ""
            : "";
    }

    private async Task<string> GetAdminTokenAsync(CancellationToken ct)
    {
        var username = config["Keycloak:Provisioning:AdminUsername"];
        var password = config["Keycloak:Provisioning:AdminPassword"];
        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password)) return "";
        var http = httpFactory.CreateClient("keycloak-admin");
        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["client_id"] = "admin-cli",
            ["username"] = username,
            ["password"] = password,
        });
        var resp = await http.PostAsync(
            $"{BaseUrl}/realms/master/protocol/openid-connect/token", form, ct);
        if (!resp.IsSuccessStatusCode) return "";
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>(ct);
        return json.TryGetProperty("access_token", out var token) ? token.GetString() ?? "" : "";
    }
}
