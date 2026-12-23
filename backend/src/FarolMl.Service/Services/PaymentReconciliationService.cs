using FarolMl.Domain;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.Services;

public sealed class PaymentReconciliationService(
    IPaymentCheckoutRepository payments)
    : IPaymentReconciliationService
{
    public async Task<string> ReconcileAsync(
        MercadoPagoPaymentDto payment, CancellationToken ct = default)
    {
        var checkout = payment.ExternalReference.Length == 0
            ? null
            : await payments.GetCheckoutByExternalReferenceAsync(
                payment.ExternalReference, ct);
        var email = checkout?.Email ?? payment.PayerEmail;
        var plan = checkout?.Plan ?? "";
        await payments.UpsertTransactionAsync(
            payment, checkout?.Id, email, plan,
            DateTimeOffset.UtcNow, ct);
        if (checkout is null)
            return "orphan";
        if (payment.Status != "approved")
            return payment.Status.Length == 0 ? "unknown" : payment.Status;
        var matches = payment.Currency == checkout.Currency
            && payment.Amount >= checkout.Amount;
        return matches ? "approved" : "mismatch";
    }
}
