using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace MpIa.Service;

/// <summary>
/// Provisionamento de usuários no Keycloak (realm MP-IA).
///
/// Quando o admin cadastra um super usuário ou um usuário comum no
/// painel, a conta precisa existir TAMBÉM no Keycloak — é ele quem faz o
/// login. Este serviço cria o usuário lá (com a senha gerada, o papel do
/// realm e o atributo `loja`), e atualiza a senha quando o admin aprova
/// uma troca.
///
/// Autenticação: usa o usuário admin do Keycloak (master) via client
/// `admin-cli` com grant de senha (Keycloak:Provisioning:AdminUsername /
/// AdminPassword — no compose, admin/admin de desenvolvimento). Em
/// produção, troque por um service account dedicado (client
/// confidential + client credentials) — a interface é a mesma, só muda
/// a obtenção do token.
///
/// Desligado por padrão fora do Docker (Keycloak:Provisioning:Enabled).
/// Quando desligado — ou se o Keycloak não responder — a criação no
/// painel continua (liberação + credencial) e a resposta avisa
/// <c>keycloak_provisioned: false</c>: aí o admin cria o usuário no
/// console do Keycloak com o mesmo username/e-mail e a senha gerada.
/// Nada é perdido: a senha gerada continua valendo como senha inicial.
/// </summary>
public sealed class KeycloakProvisioningService(
    IHttpClientFactory httpFactory, IConfiguration config,
    ILogger<KeycloakProvisioningService> log)
{
    private bool Habilitado =>
        config.GetValue("Keycloak:Provisioning:Enabled", false);

    private string BaseUrl =>
        (config["Keycloak:Url"] ?? "http://localhost:8080").TrimEnd('/');

    private string Realm => config["Keycloak:Realm"] ?? "MP-IA";

    public async Task<bool> CriarUsuarioAsync(
        string username, string email, string senha, string papel,
        string? lojaId, CancellationToken ct = default)
    {
        if (!Habilitado) return false;
        try
        {
            var admin = await TokenAdminAsync(ct);
            if (admin is null) return false;
            var http = httpFactory.CreateClient("keycloak-admin");
            http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", admin);

            var corpo = new
            {
                username,
                email,
                enabled = true,
                emailVerified = true,
                attributes = lojaId is null
                    ? new Dictionary<string, string[]>()
                    : new Dictionary<string, string[]> { ["loja"] = [lojaId] },
                credentials = new[]
                {
                    new { type = "password", value = senha, temporary = false },
                },
            };
            var resp = await http.PostAsJsonAsync(
                $"{BaseUrl}/admin/realms/{Realm}/users", corpo, ct);
            if (!resp.IsSuccessStatusCode)
            {
                log.LogWarning("Keycloak: criar usuário {Username} falhou ({Status}).",
                    username, resp.StatusCode);
                return false;
            }
            var id = await ObterIdUsuarioAsync(http, username, ct);
            if (id is null) return false;
            // Papel do realm: admin → "admin", demais → "comum". O papel
            // "super_usuario" é ajustado no console do Keycloak quando for
            // o caso — dentro da ferramenta, o que vale são as liberações.
            var papelRealm = papel == "admin" ? "admin" : "comum";
            var papelResp = await http.GetAsync(
                $"{BaseUrl}/admin/realms/{Realm}/roles/{papelRealm}", ct);
            if (!papelResp.IsSuccessStatusCode) return true; // usuário criado; papel fica para o admin
            var papelJson = await papelResp.Content.ReadFromJsonAsync<JsonElement>(ct);
            var atribuir = await http.PostAsJsonAsync(
                $"{BaseUrl}/admin/realms/{Realm}/users/{id}/role-mappings/realm",
                new[] { papelJson }, ct);
            if (!atribuir.IsSuccessStatusCode)
                log.LogWarning("Keycloak: atribuir papel {Papel} a {Username} falhou.",
                    papelRealm, username);
            return true;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Keycloak: criar usuário {Username} falhou.", username);
            return false;
        }
    }

    public async Task<bool> AtualizarSenhaAsync(
        string username, string novaSenha, CancellationToken ct = default)
    {
        if (!Habilitado) return false;
        try
        {
            var admin = await TokenAdminAsync(ct);
            if (admin is null) return false;
            var http = httpFactory.CreateClient("keycloak-admin");
            http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", admin);
            var id = await ObterIdUsuarioAsync(http, username, ct);
            if (id is null) return false;
            var resp = await http.PutAsJsonAsync(
                $"{BaseUrl}/admin/realms/{Realm}/users/{id}/reset-password",
                new { type = "password", value = novaSenha, temporary = false }, ct);
            return resp.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Keycloak: atualizar senha de {Username} falhou.", username);
            return false;
        }
    }

    private async Task<string?> ObterIdUsuarioAsync(HttpClient http, string username, CancellationToken ct)
    {
        var resp = await http.GetAsync(
            $"{BaseUrl}/admin/realms/{Realm}/users?username={Uri.EscapeDataString(username)}&exact=true", ct);
        if (!resp.IsSuccessStatusCode) return null;
        var lista = await resp.Content.ReadFromJsonAsync<JsonElement>(ct);
        return lista.ValueKind == JsonValueKind.Array && lista.GetArrayLength() > 0
            ? lista[0].GetProperty("id").GetString()
            : null;
    }

    private async Task<string?> TokenAdminAsync(CancellationToken ct)
    {
        var usuario = config["Keycloak:Provisioning:AdminUsername"];
        var senha = config["Keycloak:Provisioning:AdminPassword"];
        if (string.IsNullOrEmpty(usuario) || string.IsNullOrEmpty(senha)) return null;
        var http = httpFactory.CreateClient("keycloak-admin");
        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["client_id"] = "admin-cli",
            ["username"] = usuario,
            ["password"] = senha,
        });
        var resp = await http.PostAsync(
            $"{BaseUrl}/realms/master/protocol/openid-connect/token", form, ct);
        if (!resp.IsSuccessStatusCode) return null;
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>(ct);
        return json.TryGetProperty("access_token", out var t) ? t.GetString() : null;
    }
}
