namespace FarolMl.Domain.Interfaces;

public interface ISignupService
{
    SignupOptionsDto GetOptions();
    Task<PaymentVerificationDto> VerifyPaymentAsync(
        string email, string plan, CancellationToken ct = default);
    Task<PaymentCheckoutResponseDto> CreatePaymentCheckoutAsync(
        string email, string plan, CancellationToken ct = default);
    Task<SignupResponseDto> SignupAsync(
        SignupRequestDto dto, CancellationToken ct = default);
}
