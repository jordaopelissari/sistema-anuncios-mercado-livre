using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;
using FarolMl.Service.ExternalServices.MercadoPago;

namespace FarolMl.Service.Services;

public sealed class ConfigurablePaymentVerificationService(
    IPaymentCheckoutRepository payments,
    IMercadoPagoGatewayService gateway,
    IPaymentReconciliationService reconciliation,
    IConfiguration config,
    ILogger<ConfigurablePaymentVerificationService> log)
    : IPaymentVerificationService
{
    private bool TestPaymentAllowed =>
        config.GetValue("MercadoLivre:UseLocalIntegration", true)
        || config.GetValue("Signup:AllowUnverifiedPayment", false);

    public bool CheckoutAvailable =>
        MercadoPagoSettings.From(config).IsReady;

    public async Task<PaymentVerificationDto> VerifyAsync(
        string email, string plan, CancellationToken ct = default)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        if (TestPaymentAllowed)
            return new PaymentVerificationDto(
                true, normalizedEmail, plan);
        if (!CheckoutAvailable)
            return new PaymentVerificationDto(
                false, normalizedEmail, plan);
        var paid = await payments.GetPaidCheckoutAsync(
            normalizedEmail, plan, ct);
        if (paid is not null)
            return new PaymentVerificationDto(
                true, normalizedEmail, plan);
        await ReconcilePendingAsync(normalizedEmail, plan, ct);
        paid = await payments.GetPaidCheckoutAsync(
            normalizedEmail, plan, ct);
        return new PaymentVerificationDto(
            paid is not null, normalizedEmail, plan);
    }

    public async Task ConsumeAsync(
        string email, string plan, CancellationToken ct = default)
    {
        if (TestPaymentAllowed || !CheckoutAvailable)
            return;
        await payments.ConsumePaidCheckoutAsync(
            email.Trim().ToLowerInvariant(), plan,
            DateTimeOffset.UtcNow, ct);
    }

    private async Task ReconcilePendingAsync(
        string email, string plan, CancellationToken ct)
    {
        var checkout = await payments.ClaimReconciliationAsync(
            email, plan, DateTimeOffset.UtcNow, ct);
        if (checkout is null)
            return;
        try
        {
            var found = await gateway
                .SearchPaymentsByExternalReferenceAsync(
                    checkout.ExternalReference, ct);
            foreach (var payment in found)
                await reconciliation.ReconcileAsync(payment, ct);
        }
        catch (AppException ex)
        {
            log.LogWarning(
                "Conciliação do Mercado Pago adiada para o plano " +
                "{Plan}: {Code}", plan, ex.Code);
        }
    }
}
