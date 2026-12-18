using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.ExternalServices;

public sealed class TurnstileValidator(
    IHttpClientFactory httpFactory,
    IConfiguration config,
    ILogger<TurnstileValidator> logger) : ITurnstileValidator
{
    private readonly string _secretKey =
        config["Security:Turnstile:SecretKey"] ?? "";

    public bool Enabled => _secretKey.Length > 0;

    public async Task<bool> ValidateAsync(
        string token, string remoteIp, CancellationToken ct = default)
    {
        if (!Enabled) return true;
        if (string.IsNullOrWhiteSpace(token)) return false;
        try
        {
            var http = httpFactory.CreateClient("turnstile");
            http.Timeout = TimeSpan.FromSeconds(5);
            using var content = new FormUrlEncodedContent(
                new Dictionary<string, string>
                {
                    ["secret"] = _secretKey,
                    ["response"] = token,
                    ["remoteip"] = remoteIp,
                });
            using var response = await http.PostAsync(
                "https://challenges.cloudflare.com/turnstile/v0/siteverify",
                content, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "Turnstile siteverify answered {Status}",
                    (int)response.StatusCode);
                return false;
            }
            var result = await response.Content
                .ReadFromJsonAsync<SiteVerifyResponse>(ct);
            return result?.Success == true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {

            logger.LogWarning(ex, "Turnstile validation failed to run");
            return false;
        }
    }

    private sealed record SiteVerifyResponse(bool Success);
}
