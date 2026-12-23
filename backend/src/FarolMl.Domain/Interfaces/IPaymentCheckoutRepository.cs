namespace FarolMl.Domain.Interfaces;

public interface IPaymentCheckoutRepository
{
    Task CreateCheckoutAsync(
        PaymentCheckoutDto checkout, CancellationToken ct = default);
    Task SetPreferenceAsync(
        Guid id, string preferenceId, string initPoint,
        DateTimeOffset now, CancellationToken ct = default);
    Task SetCheckoutStatusAsync(
        Guid id, string status, DateTimeOffset now,
        CancellationToken ct = default);
    Task<PaymentCheckoutDto?> GetOpenCheckoutAsync(
        string email, string plan, decimal amount, string currency,
        DateTimeOffset now, CancellationToken ct = default);
    Task<PaymentCheckoutDto?> GetCheckoutByExternalReferenceAsync(
        string externalReference, CancellationToken ct = default);
    Task<PaymentCheckoutDto?> GetPaidCheckoutAsync(
        string email, string plan, CancellationToken ct = default);
    Task<PaymentCheckoutDto?> ClaimReconciliationAsync(
        string email, string plan, DateTimeOffset now,
        CancellationToken ct = default);
    Task UpsertTransactionAsync(
        MercadoPagoPaymentDto payment, Guid? checkoutId,
        string email, string plan, DateTimeOffset now,
        CancellationToken ct = default);
    Task<bool> ConsumePaidCheckoutAsync(
        string email, string plan, DateTimeOffset now,
        CancellationToken ct = default);
    Task RecordWebhookEventAsync(
        string requestId, string providerPaymentId, string action,
        string result, DateTimeOffset now,
        CancellationToken ct = default);
}
