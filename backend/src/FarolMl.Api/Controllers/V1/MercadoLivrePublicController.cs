using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using FarolMl.Domain;
using FarolMl.Api.Middlewares;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Controllers.V1;

[ApiController]
[Route("api/v1/ml")]
[Route("api/ml")]
[Microsoft.AspNetCore.Authorization.AllowAnonymous]
[IgnoreAntiforgeryToken]
public sealed class MercadoLivrePublicController(
    IMercadoLivreConnectionService connection,
    IConfiguration config) : ControllerBase
{
    public const string StateNonceCookie = "farolml-ml-state-nonce";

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
            var expectedNonce = Request.Cookies[StateNonceCookie] ?? "";
            Response.Cookies.Delete(StateNonceCookie,
                new CookieOptions { Path = "/" });
            await connection.HandleCallbackAsync(
                code, state, expectedNonce, ct);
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
    [RequestSizeLimit(64 * 1024)]
    public async Task<IActionResult> Webhook(CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body);
        var payload = await reader.ReadToEndAsync(ct);
        await connection.ReceiveWebhookAsync(payload, ct);
        return Ok(new { ok = true });
    }
}
