namespace MpIa.Domain.Interfaces;

public interface IPaymentVerificationService
{
    Task<PaymentVerificationDto> VerifyAsync(
        string email, string plan, CancellationToken ct = default);
}
