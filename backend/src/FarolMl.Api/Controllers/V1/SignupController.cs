using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using FarolMl.Domain;
using FarolMl.Api.Middlewares;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Controllers.V1;

[ApiController]
[Route("api/v1/signup")]
[AllowAnonymous]
public sealed class SignupController(
    ISignupService service,
    ITurnstileValidator turnstile,
    IConfiguration config) : ControllerBase
{

    [HttpGet("options")]
    [EnableRateLimiting(SecurityHardening.PublicRead)]
    public ActionResult<SignupOptionsDto> Options() => service.GetOptions();

    [HttpPost("payment-verification")]
    [EnableRateLimiting(SecurityHardening.SignupPayment)]
    [RequestSizeLimit(16 * 1024)]
    public async Task<ActionResult<PaymentVerificationDto>> VerifyPayment(
        [FromBody] SignupRequestDto dto, CancellationToken ct)
    {
        EnsureAnonymous();
        return await service.VerifyPaymentAsync(dto.Email, dto.Plan, ct);
    }

    [HttpPost("payment-checkout")]
    [EnableRateLimiting(SecurityHardening.SignupPayment)]
    [RequestSizeLimit(16 * 1024)]
    public async Task<ActionResult<PaymentCheckoutResponseDto>>
        CreatePaymentCheckout(
            [FromBody] SignupRequestDto dto, CancellationToken ct)
    {
        EnsureAnonymous();
        var ip = SecurityHardening.ClientIp(HttpContext, config);
        if (!await turnstile.ValidateAsync(dto.TurnstileToken, ip, ct))
            throw new AppException(
                "Confirme que você não é um robô e tente de novo.",
                "captcha_failed", StatusCodes.Status400BadRequest);
        return await service.CreatePaymentCheckoutAsync(
            dto.Email, dto.Plan, ct);
    }

    [HttpPost]
    [EnableRateLimiting(SecurityHardening.SignupCreate)]
    [RequestSizeLimit(16 * 1024)]
    public async Task<ActionResult<SignupResponseDto>> Signup(
        [FromBody] SignupRequestDto dto, CancellationToken ct)
    {

        EnsureAnonymous();
        var ip = SecurityHardening.ClientIp(HttpContext, config);
        if (!await turnstile.ValidateAsync(dto.TurnstileToken, ip, ct))
            return BadRequest(new
            {
                error = "Confirme que você não é um robô e tente de novo.",
                code = "captcha_failed",
            });
        return await service.SignupAsync(dto, ct);
    }

    private void EnsureAnonymous()
    {
        if (User.Identity?.IsAuthenticated == true)
            throw new AppException(
                "Você já está logado. Saia da conta para cadastrar uma loja nova.",
                "already_authenticated",
                StatusCodes.Status403Forbidden);
    }
}
