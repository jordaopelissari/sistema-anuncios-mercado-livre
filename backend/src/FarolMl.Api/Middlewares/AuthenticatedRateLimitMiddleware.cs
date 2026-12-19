using System.Threading.RateLimiting;

namespace FarolMl.Api.Middlewares;

public sealed class AuthenticatedRateLimitMiddleware
{
    private readonly RequestDelegate next;
    private readonly bool enabled;
    private readonly PartitionedRateLimiter<HttpContext> userReadLimiter;
    private readonly PartitionedRateLimiter<HttpContext> userWriteLimiter;
    private readonly PartitionedRateLimiter<HttpContext> storeReadLimiter;
    private readonly PartitionedRateLimiter<HttpContext> storeWriteLimiter;

    public AuthenticatedRateLimitMiddleware(
        RequestDelegate next, IConfiguration config)
    {
        this.next = next;
        enabled = config.GetValue("Security:RateLimit:Enabled", true);
        userReadLimiter = CreateLimiter(config,
            "authenticated-user-read", UserKey, 300, 60);
        userWriteLimiter = CreateLimiter(config,
            "authenticated-user-write", UserKey, 60, 60);
        storeReadLimiter = CreateLimiter(config,
            "authenticated-store-read", StoreKey, 900, 60);
        storeWriteLimiter = CreateLimiter(config,
            "authenticated-store-write", StoreKey, 180, 60);
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (!enabled
            || context.User.Identity?.IsAuthenticated != true
            || !context.Request.Path.StartsWithSegments("/api/v1"))
        {
            await next(context);
            return;
        }
        var write = !HttpMethods.IsGet(context.Request.Method)
            && !HttpMethods.IsHead(context.Request.Method)
            && !HttpMethods.IsOptions(context.Request.Method);
        using var userLease = await (write
                ? userWriteLimiter
                : userReadLimiter)
            .AcquireAsync(context, 1, context.RequestAborted);
        if (!userLease.IsAcquired)
        {
            await RejectAsync(context, userLease);
            return;
        }
        if (StoreKey(context).Length == 0)
        {
            await next(context);
            return;
        }
        using var storeLease = await (write
                ? storeWriteLimiter
                : storeReadLimiter)
            .AcquireAsync(context, 1, context.RequestAborted);
        if (!storeLease.IsAcquired)
        {
            await RejectAsync(context, storeLease);
            return;
        }
        await next(context);
    }

    private static PartitionedRateLimiter<HttpContext> CreateLimiter(
        IConfiguration config, string name,
        Func<HttpContext, string> partitionKey,
        int permitLimit, int windowSeconds)
    {
        var section = $"Security:RateLimit:{name}";
        var limit = config.GetValue($"{section}:PermitLimit", permitLimit);
        var window = config.GetValue(
            $"{section}:WindowSeconds", windowSeconds);
        return PartitionedRateLimiter.Create<HttpContext, string>(http =>
            RateLimitPartition.GetFixedWindowLimiter(
                partitionKey(http),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = Math.Max(1, limit),
                    Window = TimeSpan.FromSeconds(Math.Max(1, window)),
                    QueueLimit = 0,
                }));
    }

    private static string UserKey(HttpContext context) =>
        context.User.FindFirst("sub")?.Value
        ?? context.User.FindFirst("preferred_username")?.Value
        ?? context.User.Identity?.Name
        ?? context.Connection.RemoteIpAddress?.ToString()
        ?? "unknown";

    private static string StoreKey(HttpContext context) =>
        (context.User.FindFirst("store_id")?.Value
            ?? context.User.FindFirst("loja")?.Value
            ?? "").Trim().ToLowerInvariant();

    private static async Task RejectAsync(
        HttpContext context, RateLimitLease lease)
    {
        context.Response.StatusCode =
            StatusCodes.Status429TooManyRequests;
        if (lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            context.Response.Headers.RetryAfter =
                ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
        await context.Response.WriteAsJsonAsync(new
        {
            error = "Muitas requisições em pouco tempo. " +
                    "Aguarde um pouco e tente de novo.",
            code = "rate_limited",
        }, context.RequestAborted);
    }
}
