using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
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
public sealed class SignupController(
    ISignupService service,
    ITurnstileValidator turnstile,
    IConfiguration config) : ControllerBase
{
    /// <summary>Whether the Google SSO button can appear.</summary>
    [HttpGet("options")]
    [EnableRateLimiting(SecurityHardening.PublicRead)]
    public ActionResult<SignupOptionsDto> Options() => service.GetOptions();

    /// <summary>Consults the payment verification for e-mail + plan.
    /// Answers paid and the e-mail the payment is registered to.</summary>
    [HttpPost("payment-verification")]
    [EnableRateLimiting(SecurityHardening.SignupPayment)]
    [RequestSizeLimit(16 * 1024)]
    public async Task<ActionResult<PaymentVerificationDto>> VerifyPayment(
        [FromBody] SignupRequestDto dto, CancellationToken ct) =>
        await service.VerifyPaymentAsync(dto.Email, dto.Plan, ct);

    /// <summary>Creates the store and its main user with the plan's
    /// permission set and the chosen connection method.</summary>
    [HttpPost]
    [EnableRateLimiting(SecurityHardening.SignupCreate)]
    [RequestSizeLimit(16 * 1024)]
    public async Task<ActionResult<SignupResponseDto>> Signup(
        [FromBody] SignupRequestDto dto, CancellationToken ct)
    {
        // Captcha on the consequential call only: the Turnstile
        // token is single-use, and the payment check right before
        // this one is already rate-limited. Without a secret key
        // configured (dev) the validator passes everything.
        var ip = SecurityHardening.ClientIp(HttpContext, config);
        if (!await turnstile.ValidateAsync(dto.TurnstileToken, ip, ct))
            return BadRequest(new
            {
                error = "Confirme que você não é um robô e tente de novo.",
            });
        return await service.SignupAsync(dto, ct);
    }
}
