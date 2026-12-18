using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MpIa.Domain;

namespace MpIa.Service;

// ─────────────────────────────────────────────────────────────────────────────
// Token do vendedor, por company. Regras que importam:
//
// - Access token vive SÓ em memória (cache por company, com folga de
//   5 min antes do vencimento de ~6h). Nunca é gravado, nunca vai ao front.
// - Refresh token gravado criptografado; a cada renovação o ML GIRA o
//   refresh (o antigo morre), então gravar o novo é parte da renovação.
// - Renovação SERIALIZADA por company (lock): duas chamadas simultâneas
//   não renovam duas vezes — a segunda espera e usa o token novo.
//   Sem isso, a corrida queima o refresh e a loja cai para reconectar.
// - invalid_grant = refresh morto (revogado/expirado): a conexão vira
//   needs_reconnect e a tela pede reconexão. Não é erro transitório,
//   não adianta retry.
// - Singleton com IServiceScopeFactory: o repositório é scoped, o cache
//   e os locks são do processo.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>Per-company seller access token: memory cache, serialized
/// refresh, encrypted refresh token at rest.</summary>
public sealed class MercadoLivreTokenService(
    IHttpClientFactory httpFactory,
    IConfiguration config,
    IServiceScopeFactory scopes,
    MercadoLivreTokenCrypto crypto,
    ILogger<MercadoLivreTokenService> log)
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

    /// <summary>One OAuth token call (authorization_code or refresh).
    /// Returns the raw fields; invalid_grant is surfaced by name so the
    /// caller can mark the store as needs_reconnect.</summary>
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
            catch (JsonException) { /* corpo não-JSON: segue sem detalhe */ }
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

    /// <summary>Valid seller access token for the company, refreshing
    /// (serialized) when the cached one is missing or about to expire.</summary>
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
            // Quem esperou no lock usa o token que o primeiro renovou.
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

    /// <summary>Drops the cached access token (disconnect / 401), so the
    /// next call refreshes instead of reusing a dead token.</summary>
    public void Invalidate(string companyId) =>
        _cache.TryRemove(companyId, out _);
}

/// <summary>Refresh token dead (revoked/expired): reconnect, no retry.</summary>
public sealed class MercadoLivreInvalidGrantException()
    : Exception("invalid_grant");
