using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

using FarolMl.Domain.Enums;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.ExternalServices;

public sealed class KeycloakProvisioningService(
    IHttpClientFactory httpFactory, IConfiguration config,
    ILogger<KeycloakProvisioningService> log) : IKeycloakProvisioningService
{
    private bool Enabled =>
        config.GetValue("Keycloak:Provisioning:Enabled", false);

    private string BaseUrl =>
        (config["Keycloak:Url"] ?? "http://localhost:8080").TrimEnd('/');

    private string Realm => config["Keycloak:Realm"] ?? "MP-IA";

    public Task<KeycloakProvisioningStatus> CreateUserAsync(
        string username, string email, string password, string role,
        Guid companyId, CancellationToken ct = default,
        string displayName = "", string[]? requiredActions = null) =>
        CreateUserCoreAsync(
            username, email, password, role, companyId, ct,
            displayName, requiredActions, true, false);

    public Task<KeycloakProvisioningStatus>
        CreateUserWithPasswordSetupEmailAsync(
            string username, string email, string role,
            Guid companyId, CancellationToken ct = default,
            string displayName = "", string[]? requiredActions = null) =>
        CreateUserCoreAsync(
            username, email, "", role, companyId, ct,
            displayName, requiredActions, false, true);

    private async Task<KeycloakProvisioningStatus> CreateUserCoreAsync(
        string username, string email, string password, string role,
        Guid companyId, CancellationToken ct,
        string displayName, string[]? requiredActions,
        bool emailVerified, bool sendPasswordSetupEmail)
    {
        if (!Enabled)
        {
            log.LogWarning("Keycloak: provisioning disabled while creating user {Username}.", username);
            return KeycloakProvisioningStatus.Disabled;
        }
        try
        {
            var admin = await GetAdminTokenAsync(ct);
            if (admin.Length == 0) return KeycloakProvisioningStatus.Failed;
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
                emailVerified,
                firstName = nameParts.Length > 0 ? nameParts[0] : "",
                lastName = nameParts.Length > 1 ? nameParts[1] : "",
                attributes = companyId == Guid.Empty
                    ? new Dictionary<string, string[]>()
                    : new Dictionary<string, string[]> { ["store_id"] = [companyId.ToString()], ["loja"] = [companyId.ToString()] },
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
                var error = await ReadErrorAsync(resp, ct);
                if (resp.StatusCode == System.Net.HttpStatusCode.Conflict)
                {
                    log.LogWarning(
                        "Keycloak: user {Username} already exists (409 Conflict): {Error}.",
                        username, error);
                    return KeycloakProvisioningStatus.Conflict;
                }
                log.LogWarning(
                    "Keycloak: creating user {Username} failed ({Status}): {Error}.",
                    username, resp.StatusCode, error);
                return KeycloakProvisioningStatus.Failed;
            }
            var id = await GetUserIdAsync(http, username, ct);
            if (id.Length == 0)
            {
                log.LogWarning(
                    "Keycloak: user {Username} was created but could not be read back.",
                    username);
                return KeycloakProvisioningStatus.Failed;
            }

            var realmRole = role == "admin" ? "admin" : "comum";
            var roleResp = await http.GetAsync(
                $"{BaseUrl}/admin/realms/{Realm}/roles/{realmRole}", ct);
            if (!roleResp.IsSuccessStatusCode)
            {
                log.LogWarning(
                    "Keycloak: realm role {Role} lookup failed ({Status}) for user {Username}.",
                    realmRole, roleResp.StatusCode, username);
                await DeleteUserAsync(http, id, ct);
                return KeycloakProvisioningStatus.Failed;
            }
            var roleJson = await roleResp.Content.ReadFromJsonAsync<JsonElement>(ct);
            var assign = await http.PostAsJsonAsync(
                $"{BaseUrl}/admin/realms/{Realm}/users/{id}/role-mappings/realm",
                new[] { roleJson }, ct);
            if (!assign.IsSuccessStatusCode)
            {
                log.LogWarning(
                    "Keycloak: assigning role {Role} to user {Username} failed ({Status}).",
                    realmRole, username, assign.StatusCode);
                await DeleteUserAsync(http, id, ct);
                return KeycloakProvisioningStatus.Failed;
            }
            if (sendPasswordSetupEmail
                && !await SendPasswordSetupEmailAsync(http, id, ct))
            {
                await DeleteUserAsync(http, id, ct);
                return KeycloakProvisioningStatus.Failed;
            }
            return KeycloakProvisioningStatus.Created;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Keycloak: creating user {Username} failed.", username);
            return KeycloakProvisioningStatus.Failed;
        }
    }

    private async Task<bool> SendPasswordSetupEmailAsync(
        HttpClient http, string id, CancellationToken ct)
    {
        var redirectUri = config["Signup:ActivationRedirectUri"]
            ?? "https://www.farolml.com.br/";
        var url = $"{BaseUrl}/admin/realms/{Realm}/users/{id}"
            + "/execute-actions-email?client_id=mpia-front"
            + $"&redirect_uri={Uri.EscapeDataString(redirectUri)}"
            + "&lifespan=86400";
        var resp = await http.PutAsJsonAsync(
            url,
            new[] { "VERIFY_EMAIL", "UPDATE_PASSWORD" },
            ct);
        if (!resp.IsSuccessStatusCode)
            log.LogWarning(
                "Keycloak: password setup email failed ({Status}): {Error}.",
                resp.StatusCode, await ReadErrorAsync(resp, ct));
        return resp.IsSuccessStatusCode;
    }

    private async Task DeleteUserAsync(
        HttpClient http, string id, CancellationToken ct)
    {
        try
        {
            await http.DeleteAsync(
                $"{BaseUrl}/admin/realms/{Realm}/users/{id}", ct);
        }
        catch
        {
        }
    }

    public async Task<bool> UpdatePasswordAsync(
        string username, string newPassword, CancellationToken ct = default,
        bool temporary = false)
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
                new { type = "password", value = newPassword, temporary }, ct);
            return resp.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Keycloak: atualizar senha de {Username} falhou.", username);
            return false;
        }
    }

    public async Task<bool> RevokeUserSessionsAsync(
        string username, CancellationToken ct = default)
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
            var resp = await http.PostAsync(
                $"{BaseUrl}/admin/realms/{Realm}/users/{id}/logout",
                null, ct);
            return resp.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Keycloak: revogar sessões falhou.");
            return false;
        }
    }

    public async Task<bool> SetUserEnabledAsync(
        string username, bool enabled, CancellationToken ct = default)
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
            var user = await http.GetFromJsonAsync<JsonElement>(
                $"{BaseUrl}/admin/realms/{Realm}/users/{id}", ct);
            var body = new Dictionary<string, object?>();
            foreach (var property in user.EnumerateObject())
                body[property.Name] = property.Value.Clone();
            body["enabled"] = enabled;
            if (!enabled
                && user.TryGetProperty("attributes", out var attributes)
                && attributes.ValueKind == JsonValueKind.Object)
            {
                var cleaned = new Dictionary<string, object?>();
                foreach (var attribute in attributes.EnumerateObject())
                    if (attribute.Name is not ("store_id" or "loja"))
                        cleaned[attribute.Name] = attribute.Value.Clone();
                body["attributes"] = cleaned;
            }
            var resp = await http.PutAsJsonAsync(
                $"{BaseUrl}/admin/realms/{Realm}/users/{id}", body, ct);
            if (!resp.IsSuccessStatusCode) return false;
            if (!enabled)
                await http.PostAsync(
                    $"{BaseUrl}/admin/realms/{Realm}/users/{id}/logout",
                    null, ct);
            return true;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Keycloak: alterar acesso de {Username} falhou.", username);
            return false;
        }
    }

    public async Task<bool> AddRequiredActionAsync(
        string username, string action, CancellationToken ct = default)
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
            var user = await http.GetFromJsonAsync<JsonElement>(
                $"{BaseUrl}/admin/realms/{Realm}/users/{id}", ct);
            var actions = new List<string>();
            if (user.TryGetProperty("requiredActions", out var current)
                && current.ValueKind == JsonValueKind.Array)
                actions.AddRange(current.EnumerateArray()
                    .Select(a => a.GetString() ?? "")
                    .Where(a => a.Length > 0));
            if (!actions.Contains(action)) actions.Add(action);
            var body = new Dictionary<string, object?>();
            foreach (var property in user.EnumerateObject())
                body[property.Name] = property.Value.Clone();
            body["requiredActions"] = actions;
            var resp = await http.PutAsJsonAsync(
                $"{BaseUrl}/admin/realms/{Realm}/users/{id}", body, ct);
            return resp.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Keycloak: required action falhou.");
            return false;
        }
    }

    public async Task<bool> SetSecondFactorAsync(
        string username, bool totpEnabled, CancellationToken ct = default)
    {
        if (totpEnabled)
            return await AddRequiredActionAsync(
                username, "CONFIGURE_TOTP", ct);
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
            var credentials = await http.GetFromJsonAsync<JsonElement>(
                $"{BaseUrl}/admin/realms/{Realm}/users/{id}/credentials", ct);
            if (credentials.ValueKind == JsonValueKind.Array)
            {
                foreach (var credential in credentials.EnumerateArray())
                {
                    var type = credential.TryGetProperty("type", out var typeValue)
                        ? typeValue.GetString() ?? "" : "";
                    var credentialId = credential.TryGetProperty(
                        "id", out var idValue)
                        ? idValue.GetString() ?? "" : "";
                    if (type != "otp" || credentialId.Length == 0) continue;
                    var deleted = await http.DeleteAsync(
                        $"{BaseUrl}/admin/realms/{Realm}/users/{id}/credentials/{credentialId}",
                        ct);
                    if (!deleted.IsSuccessStatusCode) return false;
                }
            }
            var user = await http.GetFromJsonAsync<JsonElement>(
                $"{BaseUrl}/admin/realms/{Realm}/users/{id}", ct);
            var actions = new List<string>();
            if (user.TryGetProperty("requiredActions", out var current)
                && current.ValueKind == JsonValueKind.Array)
                actions.AddRange(current.EnumerateArray()
                    .Select(a => a.GetString() ?? "")
                    .Where(a => a.Length > 0 && a != "CONFIGURE_TOTP"));
            var body = new Dictionary<string, object?>();
            foreach (var property in user.EnumerateObject())
                body[property.Name] = property.Value.Clone();
            body["requiredActions"] = actions;
            var resp = await http.PutAsJsonAsync(
                $"{BaseUrl}/admin/realms/{Realm}/users/{id}", body, ct);
            return resp.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Keycloak: segundo fator falhou.");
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

    private static async Task<string> ReadErrorAsync(
        HttpResponseMessage response, CancellationToken ct)
    {
        var body = await response.Content.ReadAsStringAsync(ct);
        if (body.Length == 0) return "empty response body";
        try
        {
            var json = JsonDocument.Parse(body).RootElement;
            foreach (var field in new[] { "errorMessage", "error_description", "error" })
            {
                if (json.TryGetProperty(field, out var value)
                    && value.ValueKind == JsonValueKind.String
                    && (value.GetString() ?? "").Length > 0)
                    return value.GetString() ?? "";
            }
        }
        catch (JsonException)
        {
        }
        return body.Length <= 300 ? body : body[..300];
    }

    private async Task<string> GetAdminTokenAsync(CancellationToken ct)
    {
        var username = config["Keycloak:Provisioning:AdminUsername"];
        var password = config["Keycloak:Provisioning:AdminPassword"];
        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
        {
            log.LogWarning(
                "Keycloak: admin provisioning credentials are not configured "
                + "(username {AdminUsername}, password {PasswordState}).",
                string.IsNullOrEmpty(username) ? "<empty>" : username,
                string.IsNullOrEmpty(password) ? "<empty>" : "set");
            return "";
        }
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
        if (!resp.IsSuccessStatusCode)
        {
            log.LogWarning(
                "Keycloak: admin token request for master user {AdminUsername} "
                + "failed ({Status}): {Error}.",
                username, resp.StatusCode, await ReadErrorAsync(resp, ct));
            return "";
        }
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>(ct);
        var accessToken = json.TryGetProperty("access_token", out var token)
            ? token.GetString() ?? "" : "";
        if (accessToken.Length == 0)
            log.LogWarning(
                "Keycloak: admin token response did not contain an access token.");
        return accessToken;
    }
}
