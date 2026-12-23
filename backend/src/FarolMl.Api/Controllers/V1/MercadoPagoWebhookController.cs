using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using FarolMl.Domain;
using FarolMl.Api.Middlewares;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Controllers.V1;

[ApiController]
[Route("api/v1/payments/mercadopago")]
[Route("api/payments/mercadopago")]
[AllowAnonymous]
[IgnoreAntiforgeryToken]
public sealed class MercadoPagoWebhookController(
    IPaymentWebhookService service) : ControllerBase
{
    [HttpPost("webhook")]
    [EnableRateLimiting(SecurityHardening.MercadoPagoWebhook)]
    [RequestSizeLimit(64 * 1024)]
    public async Task<ActionResult<PaymentWebhookResponseDto>> Webhook(
        CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body);
        var payload = await reader.ReadToEndAsync(ct);
        var queryType = Request.Query["type"].ToString();
        if (queryType.Length == 0)
            queryType = Request.Query["topic"].ToString();
        return await service.HandleAsync(
            payload,
            queryType,
            Request.Query["data.id"].ToString(),
            Request.Headers["x-signature"].ToString(),
            Request.Headers["x-request-id"].ToString(),
            ct);
    }
}
