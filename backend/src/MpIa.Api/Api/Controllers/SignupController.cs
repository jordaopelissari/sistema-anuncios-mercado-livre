using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MpIa.Domain;

namespace MpIa.Api.Api.Controllers;

/// <summary>
/// Public signup (Assinar on the home) — the only anonymous write in
/// the API besides the legacy login. Antiforgery still applies (the
/// front fetches the token anonymously first). The payment check is
/// its own endpoint so the screen can consult it before creating:
/// today it always answers paid with the registered e-mail; the real
/// checkout replaces IPaymentVerificationService and nothing here
/// changes.
/// </summary>
[ApiController]
[Route("api/signup")]
[AllowAnonymous]
public sealed class SignupController(ISignupService service) : ControllerBase
{
    /// <summary>Whether the Google SSO button can appear.</summary>
    [HttpGet("options")]
    public ActionResult<SignupOptionsDto> Options() => service.GetOptions();

    /// <summary>Consults the payment verification for e-mail + plan.
    /// Answers paid and the e-mail the payment is registered to.</summary>
    [HttpPost("payment-verification")]
    public async Task<ActionResult<PaymentVerificationDto>> VerifyPayment(
        [FromBody] SignupRequestDto dto, CancellationToken ct) =>
        await service.VerifyPaymentAsync(dto.Email, dto.Plan, ct);

    /// <summary>Creates the store and its main user with the plan's
    /// permission set and the chosen connection method.</summary>
    [HttpPost]
    public async Task<ActionResult<SignupResponseDto>> Signup(
        [FromBody] SignupRequestDto dto, CancellationToken ct) =>
        await service.SignupAsync(dto, ct);
}
