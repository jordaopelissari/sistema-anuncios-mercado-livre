namespace FarolMl.Domain.Interfaces;

public interface IPaymentVerificationService
{
    bool CheckoutAvailable { get; }
    Task<PaymentVerificationDto> VerifyAsync(
        string email, string plan, CancellationToken ct = default);
    Task ConsumeAsync(
        string email, string plan, CancellationToken ct = default);
}
