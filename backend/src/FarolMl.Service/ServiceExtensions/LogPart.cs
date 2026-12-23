using Microsoft.Extensions.Logging;

namespace FarolMl.Service.ServiceExtensions;

public static class LogPart
{
    public const string Api = "api";
    public const string Worker = "worker";
    public const string Outbox = "outbox";
    public const string Ml = "ml";
    public const string Publish = "publish";
    public const string Sync = "sync";
    public const string Webhook = "webhook";
    public const string Auth = "auth";

    public static IDisposable? Scope(
        ILogger log, string part) =>
        log.BeginScope(new Dictionary<string, object>
        {
            ["Part"] = part,
        });

    public static string FromCategory(string category)
    {
        if (category.Contains("Outbox", StringComparison.Ordinal))
            return Outbox;
        if (category.Contains("Webhook", StringComparison.Ordinal))
            return Webhook;
        if (category.Contains("Sync", StringComparison.Ordinal)
            || category.Contains("ImportJob", StringComparison.Ordinal)
            || category.Contains("Polling", StringComparison.Ordinal))
            return Sync;
        if (category.Contains("Keycloak", StringComparison.Ordinal)
            || category.Contains("Turnstile", StringComparison.Ordinal)
            || category.Contains("Bff", StringComparison.Ordinal)
            || category.Contains("Antiforgery", StringComparison.Ordinal)
            || category.Contains("TokenRefresh", StringComparison.Ordinal)
            || category.Contains("Authentication", StringComparison.Ordinal)
            || category.Contains("Authorization", StringComparison.Ordinal))
            return Auth;
        if (category.Contains("MercadoLivre", StringComparison.Ordinal))
            return Ml;
        if (category.StartsWith("FarolMl.Worker", StringComparison.Ordinal)
            || category.Contains("Quartz", StringComparison.Ordinal))
            return Worker;
        return Api;
    }
}
