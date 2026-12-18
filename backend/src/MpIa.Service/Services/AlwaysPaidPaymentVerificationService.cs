using System.Globalization;
using System.Text;
using Microsoft.Extensions.Configuration;
using MpIa.Domain;

using MpIa.Domain.Interfaces;

using MpIa.Service.ExternalServices;

namespace MpIa.Service.Services;

public sealed class AlwaysPaidPaymentVerificationService
    : IPaymentVerificationService
{
    public Task<PaymentVerificationDto> VerifyAsync(
        string email, string plan, CancellationToken ct = default) =>
        Task.FromResult(new PaymentVerificationDto(
            true, email.Trim().ToLowerInvariant(), plan));
}
