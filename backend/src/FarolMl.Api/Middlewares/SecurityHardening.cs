using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;

namespace FarolMl.Api.Middlewares;

public static class SecurityHardening
{

    public const string SignupCreate = "public-signup-create";
    public const string SignupPayment = "public-signup-payment";
    public const string LegacyLogin = "public-legacy-login";
    public const string Webhook = "public-ml-webhook";
    public const string MercadoPagoWebhook =
        "public-mercadopago-webhook";
    public const string PublicRead = "public-read";
    public const string Health = "public-health";
    public const string ManualSync = "authenticated-ml-manual-sync";
    public const string MlTestUserCreate = "authenticated-ml-test-user";
    public const string ManagerAccessLinkCreate =
        "authenticated-manager-access-link-create";
    public const string ManagerAccessLinkConsume =
        "public-manager-access-link-consume";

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

        if (config.GetValue("Security:TrustForwardedHeaders", false))
        {
            services.Configure<ForwardedHeadersOptions>(o =>
            {
                o.ForwardedHeaders = ForwardedHeaders.XForwardedFor
                    | ForwardedHeaders.XForwardedProto;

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
                    code = "rate_limited",
                }, ct);
            };

            AddPolicy(o, config, SignupCreate,
                permitLimit: 5, windowSeconds: 600);

            AddPolicy(o, config, SignupPayment,
                permitLimit: 20, windowSeconds: 60);

            AddPolicy(o, config, LegacyLogin,
                permitLimit: 10, windowSeconds: 60);

            AddPolicy(o, config, Webhook,
                permitLimit: 600, windowSeconds: 60);

            AddPolicy(o, config, MercadoPagoWebhook,
                permitLimit: 600, windowSeconds: 60);

            AddPolicy(o, config, PublicRead,
                permitLimit: 60, windowSeconds: 60);

            AddPolicy(o, config, Health,
                permitLimit: 60, windowSeconds: 60);

            AddPolicy(o, config, ManualSync,
                permitLimit: 3, windowSeconds: 300);

            AddPolicy(o, config, MlTestUserCreate,
                permitLimit: 4, windowSeconds: 600);

            AddPolicy(o, config, ManagerAccessLinkCreate,
                permitLimit: 10, windowSeconds: 600);

            AddPolicy(o, config, ManagerAccessLinkConsume,
                permitLimit: 10, windowSeconds: 600);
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
}
