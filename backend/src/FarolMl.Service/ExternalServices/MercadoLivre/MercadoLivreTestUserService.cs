using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.ExternalServices.MercadoLivre;

public sealed class MercadoLivreTestUserService(
    IHttpClientFactory httpFactory,
    IConfiguration config,
    IMercadoLivreTokenService tokens,
    ILogger<MercadoLivreTestUserService> log)
    : IMercadoLivreTestUserService
{
    public async Task<MercadoLivreTestUserDto> CreateAsync(
        string role, CancellationToken ct = default)
    {
        var normalizedRole = role.Trim().ToLowerInvariant();
        if (normalizedRole is not ("seller" or "buyer"))
            throw new AppException(
                "Papel de teste inválido: use vendedor ou comprador.",
                "invalid_test_user_role");
        if (config.GetValue("MercadoLivre:UseLocalIntegration", true))
            throw new AppException(
                "Usuário de teste do Mercado Livre só pode ser criado " +
                "com a integração real ligada " +
                "(MercadoLivre:UseLocalIntegration=false).",
                "ml_local_integration", 409);
        tokens.EnsureConfigured();
        var token = await tokens.RequestTokenAsync(
            new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = tokens.ClientId,
                ["client_secret"] = tokens.ClientSecret,
            }, ct);
        using var http = httpFactory.CreateClient("mercadolivre");
        using var request = new HttpRequestMessage(
            HttpMethod.Post, tokens.ApiBaseUrl + "/users/test_user")
        {
            Content = new StringContent(
                "{\"site_id\":\"MLB\"}", Encoding.UTF8,
                "application/json"),
        };
        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", token.AccessToken);
        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            log.LogWarning(
                "Mercado Livre recusou criar usuário de teste {Role} " +
                "com status {Status}.",
                normalizedRole, (int)response.StatusCode);
            throw new AppException(
                "Mercado Livre recusou criar o usuário de teste " +
                $"({(int)response.StatusCode}). Se o aplicativo exigir " +
                "token do dono da conta, crie os usuários de teste " +
                "pelo DevCenter com a conta dona do aplicativo.",
                "ml_test_user_failed", 502);
        }
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        var user = new MercadoLivreTestUserDto(
            normalizedRole,
            root.TryGetProperty("id", out var id)
                && id.ValueKind == JsonValueKind.Number
                ? id.GetInt64() : 0,
            Text(root, "nickname"),
            Text(root, "email"),
            Text(root, "password"));
        if (user.Id == 0 || user.Nickname.Length == 0
            || user.Password.Length == 0)
            throw new AppException(
                "Mercado Livre respondeu sem as credenciais do " +
                "usuário de teste. Tente de novo em instantes.",
                "ml_test_user_incomplete", 502);
        log.LogInformation(
            "Usuário de teste do Mercado Livre criado para o papel " +
            "{Role}.", normalizedRole);
        return user;
    }

    private static string Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? "" : "";
}
