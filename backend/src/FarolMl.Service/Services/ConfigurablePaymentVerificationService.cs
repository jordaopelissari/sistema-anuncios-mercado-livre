using Microsoft.Extensions.Configuration;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.Services;

public sealed class ConfigurablePaymentVerificationService(IConfiguration config)
    : IPaymentVerificationService
{
    public Task<PaymentVerificationDto> VerifyAsync(
        string email, string plan, CancellationToken ct = default)
    {
        var paid = config.GetValue("MercadoLivre:UseLocalIntegration", true)
            || config.GetValue("Signup:AllowUnverifiedPayment", false);
        return Task.FromResult(new PaymentVerificationDto(
            paid, email.Trim().ToLowerInvariant(), plan));
    }
}
