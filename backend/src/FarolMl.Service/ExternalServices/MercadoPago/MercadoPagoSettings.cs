using Microsoft.Extensions.Configuration;
using FarolMl.Domain;

namespace FarolMl.Service.ExternalServices.MercadoPago;

public sealed record MercadoPagoSettings(
    bool Enabled,
    string AccessToken,
    string WebhookSecret,
    string ApiBaseUrl,
    string NotificationUrl,
    string SuccessUrl,
    string PendingUrl,
    string FailureUrl,
    string Currency,
    bool UseSandboxInitPoint,
    int CheckoutExpiresMinutes,
    IReadOnlyDictionary<string, decimal> PlanPrices)
{
    public bool IsReady =>
        Enabled
        && AccessToken.Length >= 10
        && WebhookSecret.Length >= 10
        && IsSecureUrl(ApiBaseUrl)
        && IsSecureUrl(NotificationUrl)
        && IsSecureUrl(SuccessUrl)
        && IsSecureUrl(PendingUrl)
        && IsSecureUrl(FailureUrl)
        && Currency.Length == 3
        && PlanPrices.Values.All(price => price > 0);

    public decimal PriceFor(string plan) =>
        PlanPrices.TryGetValue(plan, out var price) ? price : 0;

    public string PlanTitle(string plan) => plan switch
    {
        DomainRules.PlanBasic => "FarolML — plano Básico (mensal)",
        DomainRules.PlanMedium => "FarolML — plano Médio (mensal)",
        DomainRules.PlanComplete => "FarolML — plano Completo (mensal)",
        _ => "FarolML — assinatura mensal",
    };

    public static MercadoPagoSettings From(IConfiguration config) => new(
        config.GetValue("Signup:PaymentGatewayEnabled", false)
            && config.GetValue("MercadoPago:Enabled", false),
        (config["MercadoPago:AccessToken"] ?? "").Trim(),
        (config["MercadoPago:WebhookSecret"] ?? "").Trim(),
        (config["MercadoPago:ApiBaseUrl"]
            ?? "https://api.mercadopago.com").Trim().TrimEnd('/'),
        (config["MercadoPago:NotificationUrl"] ?? "").Trim(),
        (config["MercadoPago:SuccessUrl"] ?? "").Trim(),
        (config["MercadoPago:PendingUrl"] ?? "").Trim(),
        (config["MercadoPago:FailureUrl"] ?? "").Trim(),
        (config["MercadoPago:Currency"] ?? "BRL").Trim()
            .ToUpperInvariant(),
        config.GetValue("MercadoPago:UseSandboxInitPoint", false),
        Math.Clamp(
            config.GetValue("MercadoPago:CheckoutExpiresMinutes", 60),
            10, 1440),
        new Dictionary<string, decimal>
        {
            [DomainRules.PlanBasic] = config.GetValue(
                "MercadoPago:PlanPrices:basic", 49m),
            [DomainRules.PlanMedium] = config.GetValue(
                "MercadoPago:PlanPrices:medium", 99m),
            [DomainRules.PlanComplete] = config.GetValue(
                "MercadoPago:PlanPrices:complete", 199m),
        });

    private static bool IsSecureUrl(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
            return false;
        return uri.Scheme == Uri.UriSchemeHttps
            || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback);
    }
}
