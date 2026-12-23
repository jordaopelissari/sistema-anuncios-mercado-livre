using Microsoft.Extensions.Configuration;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;
using FarolMl.Service.ExternalServices.MercadoPago;

namespace FarolMl.Service.Services;

public sealed class PaymentCheckoutService(
    IPaymentCheckoutRepository payments,
    IMercadoPagoGatewayService gateway,
    IConfiguration config) : IPaymentCheckoutService
{
    public async Task<PaymentCheckoutResponseDto> CreateCheckoutAsync(
        string email, string plan, CancellationToken ct = default)
    {
        var settings = MercadoPagoSettings.From(config);
        if (!settings.IsReady)
            throw new AppException(
                "A cobrança dos planos ainda não está liberada. " +
                "Fale com a equipe do FarolML para assinar.",
                "payment_not_available", 503);
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var amount = settings.PriceFor(plan);
        if (amount <= 0)
            throw new AppException(
                "Escolha um plano: Básico, Médio ou Completo.");
        var now = DateTimeOffset.UtcNow;
        var paid = await payments.GetPaidCheckoutAsync(
            normalizedEmail, plan, ct);
        if (paid is not null)
            return Response(paid, "paid", "");
        var open = await payments.GetOpenCheckoutAsync(
            normalizedEmail, plan, amount, settings.Currency, now, ct);
        if (open is not null)
            return Response(open, "pending", open.InitPoint);
        var checkout = new PaymentCheckoutDto
        {
            Id = Guid.CreateVersion7(),
            Email = normalizedEmail,
            Plan = plan,
            Amount = amount,
            Currency = settings.Currency,
            Status = "pending",
            CreatedAt = now,
            UpdatedAt = now,
            ExpiresAt = now.AddMinutes(settings.CheckoutExpiresMinutes),
        };
        checkout.ExternalReference =
            "farolml-" + checkout.Id.ToString("N");
        await payments.CreateCheckoutAsync(checkout, ct);
        try
        {
            var preference = await gateway.CreatePreferenceAsync(
                checkout, ct);
            checkout.PreferenceId = preference.PreferenceId;
            checkout.InitPoint = preference.InitPoint;
            await payments.SetPreferenceAsync(
                checkout.Id, preference.PreferenceId,
                preference.InitPoint, DateTimeOffset.UtcNow, ct);
        }
        catch
        {
            await payments.SetCheckoutStatusAsync(
                checkout.Id, "failed", DateTimeOffset.UtcNow, ct);
            throw;
        }
        return Response(checkout, "pending", checkout.InitPoint);
    }

    private static PaymentCheckoutResponseDto Response(
        PaymentCheckoutDto checkout, string status, string url) => new(
            status, url, checkout.ExternalReference, checkout.Email,
            checkout.Plan, checkout.Amount, checkout.Currency,
            checkout.ExpiresAt);
}
