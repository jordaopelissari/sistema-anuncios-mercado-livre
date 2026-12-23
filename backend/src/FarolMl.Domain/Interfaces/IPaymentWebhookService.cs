namespace FarolMl.Domain.Interfaces;

public interface IPaymentWebhookService
{
    Task<PaymentWebhookResponseDto> HandleAsync(
        string payload, string queryType, string queryDataId,
        string signature, string requestId,
        CancellationToken ct = default);
}
