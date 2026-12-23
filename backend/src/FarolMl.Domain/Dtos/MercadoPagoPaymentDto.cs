namespace FarolMl.Domain;

public record MercadoPagoPaymentDto(
    string ProviderPaymentId,
    string ExternalReference,
    string Status,
    string StatusDetail,
    decimal Amount,
    string Currency,
    string PayerEmail,
    DateTimeOffset? ApprovedAt);
