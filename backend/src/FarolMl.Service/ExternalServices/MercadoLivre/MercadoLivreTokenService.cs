using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.ExternalServices.MercadoLivre;

public sealed class MercadoLivreTokenService(
    IHttpClientFactory httpFactory,
    IConfiguration config,
    IServiceScopeFactory scopes,
    IMercadoLivreTokenCrypto crypto,
    ILogger<MercadoLivreTokenService> log) : IMercadoLivreTokenService
{
    private readonly ConcurrentDictionary<string, (string Token, DateTime ExpiresAt)>
        _cache = new();
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();

    public string ClientId => config["MercadoLivre:ClientId"] ?? "";
    public string ClientSecret => config["MercadoLivre:ClientSecret"] ?? "";
    public string RedirectUri =>
        config["MercadoLivre:RedirectUri"] ?? "https://httpbin.org/post";
    public string ApiBaseUrl =>
        (config["MercadoLivre:ApiBaseUrl"] ?? "https://api.mercadolibre.com")
            .TrimEnd('/');
    public string AuthBaseUrl =>
        (config["MercadoLivre:AuthBaseUrl"]
            ?? "https://auth.mercadolivre.com.br").TrimEnd('/');

    public void EnsureConfigured()
    {
        if (string.IsNullOrWhiteSpace(ClientId)
            || string.IsNullOrWhiteSpace(ClientSecret))
            throw new AppException(
                "Integração real do Mercado Livre sem ClientId/ClientSecret: " +
                "preencha por variável de ambiente " +
                "(MercadoLivre__ClientId / MercadoLivre__ClientSecret), " +
                "nunca versionado.");
    }

    public async Task<(string AccessToken, string RefreshToken,
        int ExpiresIn, string Scope, long UserId)> RequestTokenAsync(
        Dictionary<string, string> form, CancellationToken ct = default)
    {
        EnsureConfigured();
        using var http = httpFactory.CreateClient("mercadolivre");
        using var request = new HttpRequestMessage(
            HttpMethod.Post, ApiBaseUrl + "/oauth/token")
        {
            Content = new FormUrlEncodedContent(form),
        };
        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            var error = "";
            try
            {
                using var errorJson = JsonDocument.Parse(body);
                if (errorJson.RootElement.TryGetProperty("error", out var e))
                    error = e.GetString() ?? "";
            }
            catch (JsonException) {  }
            if (error == "invalid_grant")
                throw new MercadoLivreInvalidGrantException();
            throw new AppException(
                $"Mercado Livre recusou o token ({(int)response.StatusCode}" +
                (error.Length > 0 ? $", {error}" : "") + ").");
        }
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        return (
            root.TryGetProperty("access_token", out var at)
                ? at.GetString() ?? "" : "",
            root.TryGetProperty("refresh_token", out var rt)
                ? rt.GetString() ?? "" : "",
            root.TryGetProperty("expires_in", out var exp)
                ? exp.GetInt32() : 21600,
            root.TryGetProperty("scope", out var scope)
                ? scope.GetString() ?? "" : "",
            root.TryGetProperty("user_id", out var uid)
                && uid.ValueKind == JsonValueKind.Number
                ? uid.GetInt64() : 0);
    }

    public async Task<string> GetSellerTokenAsync(
        string companyId, CancellationToken ct = default)
    {
        if (_cache.TryGetValue(companyId, out var cached)
            && DateTime.UtcNow < cached.ExpiresAt)
            return cached.Token;
        var gate = _locks.GetOrAdd(companyId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {

            if (_cache.TryGetValue(companyId, out cached)
                && DateTime.UtcNow < cached.ExpiresAt)
                return cached.Token;
            using var scope = scopes.CreateScope();
            var repo = scope.ServiceProvider
                .GetRequiredService<IMlConnectionRepository>();
            var connection = await repo.GetConnectionAsync(companyId, ct)
                ?? throw new AppException(
                    "Loja não conectada ao Mercado Livre: conecte pela " +
                    "tela de conexão antes de sincronizar.");
            if (connection.Status == "needs_reconnect"
                || connection.RefreshTokenEncrypted.Length == 0)
                throw new AppException(
                    "Conexão com o Mercado Livre expirada: reconecte a loja.");
            var refresh = crypto.Decrypt(connection.RefreshTokenEncrypted);
            try
            {
                var token = await RequestTokenAsync(
                    new Dictionary<string, string>
                    {
                        ["grant_type"] = "refresh_token",
                        ["client_id"] = ClientId,
                        ["client_secret"] = ClientSecret,
                        ["refresh_token"] = refresh,
                    }, ct);
                if (token.RefreshToken.Length > 0)
                    await repo.UpdateRefreshTokenAsync(
                        companyId, crypto.Encrypt(token.RefreshToken),
                        DateTime.UtcNow, ct);
                _cache[companyId] = (
                    token.AccessToken,
                    DateTime.UtcNow.AddSeconds(
                        Math.Max(60, token.ExpiresIn - 300)));
                return token.AccessToken;
            }
            catch (MercadoLivreInvalidGrantException)
            {
                _cache.TryRemove(companyId, out _);
                await repo.SetConnectionStatusAsync(
                    companyId, "needs_reconnect",
                    "Refresh token recusado (invalid_grant): reconecte a loja.",
                    DateTime.UtcNow, ct);
                log.LogWarning(
                    "Mercado Livre: invalid_grant para a company {CompanyId}; " +
                    "conexão marcada como needs_reconnect.", companyId);
                throw new AppException(
                    "Conexão com o Mercado Livre expirada: reconecte a loja.");
            }
        }
        finally
        {
            gate.Release();
        }
    }

    public void Invalidate(string companyId) =>
        _cache.TryRemove(companyId, out _);
}
