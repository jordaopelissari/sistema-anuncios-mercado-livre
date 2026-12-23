using AutoMapper;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;
using FarolMl.Repository.Base;
using FarolMl.Repository.Entities;

namespace FarolMl.Repository;

public sealed class PaymentCheckoutRepository(
    IDbConnectionFactory factory, IMapper mapper)
    : RepositoryBase(factory, mapper), IPaymentCheckoutRepository
{
    public Task CreateCheckoutAsync(
        PaymentCheckoutDto checkout, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_payment_checkout_create(@p_id, @p_email, @p_plan, @p_amount, @p_currency, @p_external_reference, @p_expires_at, @p_now)",
            new
            {
                p_id = checkout.Id,
                p_email = checkout.Email,
                p_plan = checkout.Plan,
                p_amount = checkout.Amount,
                p_currency = checkout.Currency,
                p_external_reference = checkout.ExternalReference,
                p_expires_at = checkout.ExpiresAt,
                p_now = checkout.CreatedAt,
            }, ct);

    public Task SetPreferenceAsync(
        Guid id, string preferenceId, string initPoint,
        DateTimeOffset now, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_payment_checkout_set_preference(@p_id, @p_preference_id, @p_init_point, @p_now)",
            new
            {
                p_id = id,
                p_preference_id = preferenceId,
                p_init_point = initPoint,
                p_now = now,
            }, ct);

    public Task SetCheckoutStatusAsync(
        Guid id, string status, DateTimeOffset now,
        CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_payment_checkout_set_status(@p_id, @p_status, @p_now)",
            new { p_id = id, p_status = status, p_now = now }, ct);

    public Task<PaymentCheckoutDto?> GetOpenCheckoutAsync(
        string email, string plan, decimal amount, string currency,
        DateTimeOffset now, CancellationToken ct = default) =>
        QueryDtoAsync<PaymentCheckout, PaymentCheckoutDto>(
            "SELECT * FROM sp_payment_checkout_get_open(@p_email, @p_plan, @p_amount, @p_currency, @p_now)",
            new
            {
                p_email = email,
                p_plan = plan,
                p_amount = amount,
                p_currency = currency,
                p_now = now,
            }, ct);

    public Task<PaymentCheckoutDto?> GetCheckoutByExternalReferenceAsync(
        string externalReference, CancellationToken ct = default) =>
        QueryDtoAsync<PaymentCheckout, PaymentCheckoutDto>(
            "SELECT * FROM sp_payment_checkout_get_by_external_reference(@p_external_reference)",
            new { p_external_reference = externalReference }, ct);

    public Task<PaymentCheckoutDto?> GetPaidCheckoutAsync(
        string email, string plan, CancellationToken ct = default) =>
        QueryDtoAsync<PaymentCheckout, PaymentCheckoutDto>(
            "SELECT * FROM sp_payment_checkout_get_paid(@p_email, @p_plan)",
            new { p_email = email, p_plan = plan }, ct);

    public Task<PaymentCheckoutDto?> ClaimReconciliationAsync(
        string email, string plan, DateTimeOffset now,
        CancellationToken ct = default) =>
        QueryDtoAsync<PaymentCheckout, PaymentCheckoutDto>(
            "SELECT * FROM sp_payment_checkout_claim_reconciliation(@p_email, @p_plan, @p_now)",
            new { p_email = email, p_plan = plan, p_now = now }, ct);

    public Task UpsertTransactionAsync(
        MercadoPagoPaymentDto payment, Guid? checkoutId,
        string email, string plan, DateTimeOffset now,
        CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_payment_transaction_upsert(@p_checkout_id, @p_provider_payment_id, @p_external_reference, @p_email, @p_plan, @p_amount, @p_currency, @p_status, @p_status_detail, @p_approved_at, @p_now)",
            new
            {
                p_checkout_id = checkoutId,
                p_provider_payment_id = payment.ProviderPaymentId,
                p_external_reference = payment.ExternalReference,
                p_email = email,
                p_plan = plan,
                p_amount = payment.Amount,
                p_currency = payment.Currency,
                p_status = payment.Status,
                p_status_detail = payment.StatusDetail,
                p_approved_at = payment.ApprovedAt,
                p_now = now,
            }, ct);

    public Task<bool> ConsumePaidCheckoutAsync(
        string email, string plan, DateTimeOffset now,
        CancellationToken ct = default) =>
        QueryFunctionScalarAsync<bool>(
            "SELECT sp_payment_checkout_consume(@p_email, @p_plan, @p_now)",
            new { p_email = email, p_plan = plan, p_now = now }, ct);

    public Task RecordWebhookEventAsync(
        string requestId, string providerPaymentId, string action,
        string result, DateTimeOffset now,
        CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_payment_webhook_event_record(@p_request_id, @p_provider_payment_id, @p_action, @p_result, @p_now)",
            new
            {
                p_request_id = requestId,
                p_provider_payment_id = providerPaymentId,
                p_action = action,
                p_result = result,
                p_now = now,
            }, ct);
}
