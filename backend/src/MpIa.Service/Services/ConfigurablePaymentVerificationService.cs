using Microsoft.Extensions.Configuration;
using MpIa.Domain;
using MpIa.Domain.Interfaces;

namespace MpIa.Service.Services;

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
