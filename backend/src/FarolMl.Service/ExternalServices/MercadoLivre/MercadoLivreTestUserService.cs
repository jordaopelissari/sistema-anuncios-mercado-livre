using System.Net;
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
        using var deadline = CancellationTokenSource
            .CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(20));
        var testSellers = (await connections
                .ListConnectedAsync(deadline.Token))
            .Where(connection =>
                connection.Status == "connected"
                && connection.RefreshTokenEncrypted.Length > 0
                && connection.Nickname.StartsWith(
                    "TESTUSER", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (testSellers.Any(connection =>
                connection.MlUserId == userId))
            throw new AppException(
                "O ID informado é de um vendedor de teste " +
                "conectado, não do comprador. Confira o ID do " +
                "comprador de teste; nenhum saldo foi adicionado.",
                "ml_test_user_is_seller", 422);
        if (testSellers.Count > 1)
            throw new AppException(
                "Há mais de um vendedor de teste conectado e não " +
                "dá para saber qual par usar. Desconecte os " +
                "vendedores de teste que não forem o par do " +
                "comprador; nenhum saldo foi adicionado.",
                "ml_test_seller_ambiguous", 409);
        var seller = testSellers.FirstOrDefault()
            ?? throw new AppException(
                "Conecte um vendedor de teste do Mercado Livre a uma " +
                "loja antes de adicionar saldo: o Mercado Pago exige " +
                "o token OAuth desse vendedor.",
                "ml_test_seller_not_connected", 409);
        string accessToken;
        using (var tokenTimeout = CancellationTokenSource
                   .CreateLinkedTokenSource(deadline.Token))
        {
            tokenTimeout.CancelAfter(TimeSpan.FromSeconds(8));
            try
            {
                accessToken = await tokens.GetSellerTokenAsync(
                    seller.CompanyId, tokenTimeout.Token);
            }
            catch (Exception error) when (
                error is HttpRequestException
                || (error is TaskCanceledException
                    && !ct.IsCancellationRequested))
            {
                log.LogError(error,
                    "Timeout ao obter token do vendedor de teste " +
                    "{SellerId} para adicionar saldo; nenhuma chamada " +
                    "de saldo foi feita.", seller.MlUserId);
                throw new AppException(
                    "Não foi possível obter o token do vendedor de " +
                    "teste a tempo. Nenhum saldo foi adicionado; " +
                    "tente uma única vez de novo.",
                    "ml_test_seller_token_timeout", 502);
            }
        }
        EnsureSellerTokenRelation(accessToken, seller);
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
        log.LogInformation(
            "Adicionando saldo fictício de {Amount} ao comprador de " +
            "teste {BuyerId} com o vendedor de teste {SellerId}.",
            input.Amount, userId, seller.MlUserId);
        HttpResponseMessage response;
        var startedAt = DateTime.UtcNow;
        using var timeout = CancellationTokenSource
            .CreateLinkedTokenSource(deadline.Token);
        try
        {
            response = await http.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead,
                timeout.Token);
        }
        catch (Exception error) when (
            error is HttpRequestException
            || (error is TaskCanceledException
                && !ct.IsCancellationRequested))
        {
            log.LogError(error,
                "Resultado desconhecido ao adicionar saldo fictício " +
                "de {Amount} ao comprador de teste {BuyerId} com o " +
                "vendedor de teste {SellerId}: a chamada ao Mercado " +
                "Pago falhou sem resposta em {ElapsedMs} ms.",
                input.Amount, userId, seller.MlUserId,
                (long)(DateTime.UtcNow - startedAt).TotalMilliseconds);
            throw new AppException(
                "Resultado desconhecido: a chamada ao Mercado Pago " +
                "falhou sem resposta e o saldo pode ou não ter sido " +
                "creditado. Não repita a adição; confira o saldo do " +
                "comprador de teste no checkout antes de tentar de novo.",
                "ml_test_user_balance_unknown", 502);
        }
        using var _ = response;
        if (!response.IsSuccessStatusCode)
        {
            var providerCode = "";
            try
            {
                providerCode = ProviderCode(await response.Content
                    .ReadAsStringAsync(timeout.Token));
            }
            catch (Exception error) when (
                error is HttpRequestException
                || error is TaskCanceledException) { }
            log.LogWarning(
                "Mercado Pago recusou adicionar saldo ao usuário de " +
                "teste com status {Status} e código {ProviderCode} " +
                "(app {ClientId}, vendedor {SellerId}, comprador {BuyerId}).",
                (int)response.StatusCode, providerCode, tokens.ClientId,
                seller.MlUserId, userId);
            if (response.StatusCode == HttpStatusCode.NotFound)
                throw new AppException(
                    "Mercado Pago não encontrou esse comprador de " +
                    "teste para o vendedor conectado (status 404). " +
                    "Crie vendedor e comprador de teste pelo mesmo " +
                    "aplicativo, conecte esse vendedor e confira o " +
                    "ID do comprador; nenhum saldo foi adicionado.",
                    "ml_test_user_balance_not_found", 422);
            throw new AppException(
                "Mercado Pago recusou adicionar o saldo de teste " +
                $"(status {(int)response.StatusCode}" +
                (providerCode.Length > 0
                    ? $", código {providerCode}" : "") +
                "). Confira se o ID é do comprador de teste e se o " +
                "vendedor de teste conectado foi criado por este " +
                "aplicativo; não repita em sequência.",
                "ml_test_user_balance_failed", 502);
        }
        log.LogInformation(
            "Saldo fictício de {Amount} adicionado ao comprador de " +
            "teste {BuyerId} com o vendedor de teste {SellerId} " +
            "(status {Status}).",
            input.Amount, userId, seller.MlUserId,
            (int)response.StatusCode);
        return input;
    }

    private void EnsureSellerTokenRelation(
        string accessToken, MlConnectionDto seller)
    {
        var parts = accessToken.Split('-');
        if (parts.Length < 5 || parts[0] != "APP_USR"
            || parts[1] != tokens.ClientId
            || parts[^1] != seller.MlUserId.ToString(
                CultureInfo.InvariantCulture))
            throw new AppException(
                "O token OAuth conectado não pertence ao vendedor de " +
                "teste deste aplicativo. Reconecte o vendedor de teste " +
                "antes de adicionar saldo.",
                "ml_test_seller_token_mismatch", 409);
    }

    private static string ProviderCode(string body)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            var root = json.RootElement;
            foreach (var name in new[] { "code", "error" })
                if (root.TryGetProperty(name, out var value))
                {
                    var code = SafeCode(value);
                    if (code.Length > 0) return code;
                }
            if (root.TryGetProperty("cause", out var cause)
                && cause.ValueKind == JsonValueKind.Array)
                foreach (var item in cause.EnumerateArray())
                    if (item.TryGetProperty("code", out var value))
                    {
                        var code = SafeCode(value);
                        if (code.Length > 0) return code;
                    }
        }
        catch (JsonException) { }
        return "";
    }

    private static string SafeCode(JsonElement value)
    {
        var raw = value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? "",
            JsonValueKind.Number => value.GetRawText(),
            _ => "",
        };
        var safe = new string(raw.Where(ch =>
            char.IsAsciiLetterOrDigit(ch) || ch is '_' or '-' or '.')
            .Take(64).ToArray());
        return safe == raw ? safe : "";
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
