using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;

namespace MpIa.Api;

/// <summary>
/// Hardening for the public surface (api.farolml.com.br behind the
/// Cloudflare Tunnel): security headers on every response, per-IP
/// rate limits on the anonymous endpoints and forwarded-header trust
/// only when configured (production, where the tunnel is the only
/// way in). Everything is tunable by environment/appsettings under
/// "Security"; dev defaults keep the current behaviour working.
/// The per-store Mercado Livre limiter is a separate concern and is
/// not touched here. Edge rules (WAF) complement this — see
/// docs/seguranca-endpoints-publicos.md.
/// </summary>
public static class SecurityHardening
{
    // Policy names used by [EnableRateLimiting] / RequireRateLimiting.
    public const string SignupCreate = "public-signup-create";
    public const string SignupPayment = "public-signup-payment";
    public const string LegacyLogin = "public-legacy-login";
    public const string Webhook = "public-ml-webhook";
    public const string PublicRead = "public-read";

    /// <summary>Client IP for rate limiting and Turnstile. Behind the
    /// tunnel every request arrives from cloudflared on localhost, so
    /// production trusts CF-Connecting-IP (set by Cloudflare, and the
    /// tunnel is the only ingress). In dev the header is ignored —
    /// anyone could spoof it on a direct connection.</summary>
    public static string ClientIp(HttpContext http, IConfiguration config)
    {
        if (config.GetValue("Security:TrustCloudflareIpHeader", false))
        {
            var forwarded = http.Request.Headers["CF-Connecting-IP"]
                .ToString().Trim();
            if (forwarded.Length > 0) return forwarded;
        }
        return http.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }

    public static IServiceCollection AddPublicEndpointHardening(
        this IServiceCollection services, IConfiguration config)
    {
        // X-Forwarded-Proto/For from cloudflared: only trusted when
        // configured, because on a direct connection anyone can send
        // them. With it on, Request.IsHttps reflects the public
        // https://api.farolml.com.br hop (HSTS, secure cookies).
        if (config.GetValue("Security:TrustForwardedHeaders", false))
        {
            services.Configure<ForwardedHeadersOptions>(o =>
            {
                o.ForwardedHeaders = ForwardedHeaders.XForwardedFor
                    | ForwardedHeaders.XForwardedProto;
                // The proxy is cloudflared on the same machine; there
                // is no fixed proxy IP list to pin.
                o.KnownIPNetworks.Clear();
                o.KnownProxies.Clear();
            });
        }

        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = async (context, ct) =>
            {
                var http = context.HttpContext;
                if (context.Lease.TryGetMetadata(
                        MetadataName.RetryAfter, out var retryAfter))
                    http.Response.Headers.RetryAfter =
                        ((int)Math.Ceiling(retryAfter.TotalSeconds))
                        .ToString();
                http.Response.ContentType = "application/json";
                await http.Response.WriteAsJsonAsync(new
                {
                    error = "Muitas tentativas em pouco tempo. " +
                            "Aguarde um pouco e tente de novo.",
                }, ct);
            };

            // Creating a store is the consequential public write:
            // a handful per IP per window is plenty for a human.
            AddPolicy(o, config, SignupCreate,
                permitLimit: 5, windowSeconds: 600);
            // The payment check runs right before creation in the
            // same flow, so it gets more room — still bounded.
            AddPolicy(o, config, SignupPayment,
                permitLimit: 20, windowSeconds: 60);
            // Legacy password login (dev only, off by default):
            // classic credential-stuffing shape, keep it tight.
            AddPolicy(o, config, LegacyLogin,
                permitLimit: 10, windowSeconds: 60);
            // Mercado Livre webhook: NEVER tight. ML delivers from
            // shared egress IPs and a refused delivery retries, then
            // can deactivate the topic for the whole application.
            // This is only a flood ceiling, far above legit volume.
            AddPolicy(o, config, Webhook,
                permitLimit: 600, windowSeconds: 60);
            // Anonymous reads (signup options, public files, health,
            // antiforgery token): generous, just anti-scraping.
            AddPolicy(o, config, PublicRead,
                permitLimit: 300, windowSeconds: 60);
        });
        return services;
    }

    private static void AddPolicy(
        RateLimiterOptions options, IConfiguration config, string name,
        int permitLimit, int windowSeconds)
    {
        var section = $"Security:RateLimit:{name}";
        var limit = config.GetValue($"{section}:PermitLimit", permitLimit);
        var window = config.GetValue($"{section}:WindowSeconds", windowSeconds);
        var enabled = config.GetValue("Security:RateLimit:Enabled", true);
        options.AddPolicy(name, http =>
            RateLimitPartition.GetFixedWindowLimiter(
                enabled ? ClientIp(http, config) : "disabled",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = enabled ? Math.Max(1, limit) : int.MaxValue,
                    Window = TimeSpan.FromSeconds(Math.Max(1, window)),
                    QueueLimit = 0,
                }));
    }

    /// <summary>Security headers on every response. The API serves
    /// JSON and public images only — nothing here should ever be
    /// framed, sniffed into another type or cached by a shared
    /// cache (except the public files, which are public on purpose).</summary>
    public static IApplicationBuilder UseSecurityHeaders(
        this IApplicationBuilder app) =>
        app.Use(async (http, next) =>
        {
            var headers = http.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Cross-Origin-Resource-Policy"] = "same-site";
            headers["Permissions-Policy"] =
                "camera=(), microphone=(), geolocation=(), payment=()";
            if (http.Request.IsHttps)
                headers["Strict-Transport-Security"] =
                    "max-age=31536000; includeSubDomains";
            if (http.Request.Path.StartsWithSegments("/api")
                && !http.Request.Path.StartsWithSegments("/api/files"))
                headers["Cache-Control"] = "no-store";
            await next();
        });
}
