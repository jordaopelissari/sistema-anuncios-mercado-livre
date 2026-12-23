using System.Net.Http.Headers;
using System.Globalization;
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
    IMlConnectionRepository connections,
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
        EnsureRealIntegration();
        var token = await RequestAppTokenAsync(ct);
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

    public async Task<AddMercadoLivreTestUserBalanceDto> AddBalanceAsync(
        AddMercadoLivreTestUserBalanceDto input,
        CancellationToken ct = default)
    {
        if (!long.TryParse(input.UserId, NumberStyles.None,
                CultureInfo.InvariantCulture, out var userId)
            || userId <= 0)
            throw new AppException(
                "Informe o ID numérico do usuário de teste.",
                "invalid_test_user_id");
        if (input.Amount is < 100m or > 50000m)
            throw new AppException(
                "O saldo de teste no Brasil deve ficar entre " +
                "R$ 100 e R$ 50.000 por adição.",
                "invalid_test_user_amount");
        EnsureRealIntegration();
        var seller = (await connections.ListConnectedAsync(ct))
            .Where(connection =>
                connection.Status == "connected"
                && connection.MlUserId != userId
                && connection.RefreshTokenEncrypted.Length > 0
                && connection.Nickname.StartsWith(
                    "TESTUSER", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(connection => connection.ConnectedAt)
            .ThenByDescending(connection => connection.UpdatedAt)
            .FirstOrDefault()
            ?? throw new AppException(
                "Conecte um vendedor de teste do Mercado Livre a uma " +
                "loja antes de adicionar saldo: o Mercado Pago exige " +
                "o token OAuth desse vendedor.",
                "ml_test_seller_not_connected", 409);
        var accessToken = await tokens.GetSellerTokenAsync(
            seller.CompanyId, ct);
        using var http = httpFactory.CreateClient("mercadolivre");
        using var request = new HttpRequestMessage(
            HttpMethod.Put,
            "https://api.mercadopago.com/test_user/" +
            userId.ToString(CultureInfo.InvariantCulture) +
            "/account_money")
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new { amount = input.Amount }),
                Encoding.UTF8, "application/json"),
        };
        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            log.LogWarning(
                "Mercado Pago recusou adicionar saldo ao usuário de " +
                "teste com status {Status}.",
                (int)response.StatusCode);
            throw new AppException(
                "Mercado Pago recusou adicionar o saldo de teste " +
                $"({(int)response.StatusCode}). Confira se o ID é do " +
                "comprador de teste e se o vendedor de teste conectado " +
                "foi criado por este aplicativo; não repita em sequência.",
                "ml_test_user_balance_failed", 502);
        }
        log.LogInformation(
            "Saldo fictício adicionado ao usuário de teste do " +
            "Mercado Pago.");
        return input;
    }

    private void EnsureRealIntegration()
    {
        if (config.GetValue("MercadoLivre:UseLocalIntegration", true))
            throw new AppException(
                "Usuário de teste do Mercado Livre só pode ser usado " +
                "com a integração real ligada " +
                "(MercadoLivre:UseLocalIntegration=false).",
                "ml_local_integration", 409);
        tokens.EnsureConfigured();
    }

    private Task<(string AccessToken, string RefreshToken, int ExpiresIn,
        string Scope, long UserId)> RequestAppTokenAsync(
        CancellationToken ct) =>
        tokens.RequestTokenAsync(
            new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = tokens.ClientId,
                ["client_secret"] = tokens.ClientSecret,
            }, ct);

    private static string Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? "" : "";
}
