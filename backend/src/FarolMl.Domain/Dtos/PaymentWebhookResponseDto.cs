namespace FarolMl.Domain;

public record PaymentWebhookResponseDto(
    bool Ok,
    bool Processed,
    string Status);
