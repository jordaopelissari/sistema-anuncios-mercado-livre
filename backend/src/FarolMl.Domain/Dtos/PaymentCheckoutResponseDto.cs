namespace FarolMl.Domain;

public record PaymentCheckoutResponseDto(
    string Status,
    string CheckoutUrl,
    string ExternalReference,
    string Email,
    string Plan,
    decimal Amount,
    string Currency,
    DateTimeOffset ExpiresAt);
