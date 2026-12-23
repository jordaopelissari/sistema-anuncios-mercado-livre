namespace FarolMl.Domain.Interfaces;

public interface IPaymentCheckoutService
{
    Task<PaymentCheckoutResponseDto> CreateCheckoutAsync(
        string email, string plan, CancellationToken ct = default);
}
