using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MpIa.Domain;
using MpIa.Api.Middlewares;
using MpIa.Domain.Interfaces;

namespace MpIa.Api.Controllers.V1;

[ApiController]
[Route("api/v1/ml")]
[Route("api/ml")]
[Microsoft.AspNetCore.Authorization.AllowAnonymous]
[IgnoreAntiforgeryToken]
public sealed class MercadoLivrePublicController(
    IMercadoLivreConnectionService connection,
    IConfiguration config) : ControllerBase
{

    [HttpGet("callback")]
    [EnableRateLimiting(SecurityHardening.PublicRead)]
    public async Task<IActionResult> Callback(
        [FromQuery] string code = "",
        [FromQuery] string state = "",
        CancellationToken ct = default)
    {
        var front = (config["MercadoLivre:FrontendReturnUrl"]
            ?? "http://localhost:5173/").TrimEnd('/');
        try
        {
            if (code.Length == 0 || state.Length == 0)
                throw new AppException("Callback sem code/state.");
            await connection.HandleCallbackAsync(code, state, ct);
            return Redirect(front + "/?ml=conectado");
        }
        catch (AppException ex)
        {
            return Redirect(front + "/?ml=erro&motivo=" +
                Uri.EscapeDataString(ex.Message));
        }
    }

    [HttpPost("webhook")]

    [EnableRateLimiting(SecurityHardening.Webhook)]
    [RequestSizeLimit(1024 * 1024)]
    public async Task<IActionResult> Webhook(CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body);
        var payload = await reader.ReadToEndAsync(ct);
        await connection.ReceiveWebhookAsync(payload, ct);
        return Ok(new { ok = true });
    }
}
