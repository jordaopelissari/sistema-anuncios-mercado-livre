using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using FarolMl.Domain;
using FarolMl.Api.Filters;
using FarolMl.Api.Middlewares;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Controllers.V1;

[ApiController]
[Route("api/v1/ml/connection")]
public sealed class MercadoLivreConnectionController(
    IMercadoLivreConnectionService connection,
    IPermissionService permissions) : ControllerBase
{
    private string Username =>
        User.FindFirst("preferred_username")?.Value
        ?? User.Identity?.Name ?? "";

    private Task<bool> CanManageAsync(
        Guid companyId, CancellationToken ct) =>
        permissions.CanManageMercadoLivreConnectionAsync(
            companyId, Username, User.IsInRole("admin"), ct);

    [HttpGet]
    public async Task<IActionResult> Status(
        [FromQuery(Name = "store_id")] Guid storeId, CancellationToken ct)
    {
        var status = await connection.GetStatusAsync(storeId, ct);
        return Ok(status with
        {
            CanManageConnection = await CanManageAsync(storeId, ct),
        });
    }

    [HttpPost("start")]
    [RequireStepUp]
    public async Task<IActionResult> Start(
        [FromQuery(Name = "store_id")] Guid storeId, CancellationToken ct)
    {
        if (!await CanManageAsync(storeId, ct))
            return StatusCode(403, new
            {
                error = "Só o super usuário da loja, com a liberação de " +
                        "conectar o Mercado Livre, pode conectar a conta.",
            });
        var nonce = Convert.ToHexString(
            System.Security.Cryptography.RandomNumberGenerator
                .GetBytes(32)).ToLowerInvariant();
        Response.Cookies.Append(
            MercadoLivrePublicController.StateNonceCookie, nonce,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                Path = "/",
                MaxAge = TimeSpan.FromMinutes(15),
                IsEssential = true,
            });
        return Ok(new MlConnectStartDto(
            connection.BuildAuthorizationUrl(storeId, Username, nonce)));
    }

    [HttpPost("disconnect")]
    [RequireStepUp]
    public async Task<IActionResult> Disconnect(
        [FromQuery(Name = "store_id")] Guid storeId, CancellationToken ct)
    {
        if (!await CanManageAsync(storeId, ct))
            return StatusCode(403, new
            {
                error = "Só o super usuário da loja, com a liberação de " +
                        "conectar o Mercado Livre, pode desconectar a conta.",
            });
        await connection.DisconnectAsync(storeId, ct);
        var status = await connection.GetStatusAsync(storeId, ct);
        return Ok(status with { CanManageConnection = true });
    }

    [HttpPost("import")]
    [RequireStepUp]
    public async Task<IActionResult> Import(
        [FromQuery(Name = "store_id")] Guid storeId, CancellationToken ct)
    {
        if (!await CanManageAsync(storeId, ct))
            return StatusCode(403, new
            {
                error = "Só o super usuário da loja, com a liberação de " +
                        "conectar o Mercado Livre, pode importar anúncios.",
            });
        return Ok(await connection.StartImportAsync(storeId, ct));
    }

    [HttpPost("sync")]
    [RequireStepUp]
    [EnableRateLimiting(SecurityHardening.ManualSync)]
    public async Task<IActionResult> Sync(
        [FromQuery(Name = "store_id")] Guid storeId, CancellationToken ct)
    {
        if (!await CanManageAsync(storeId, ct))
            return StatusCode(403, new
            {
                error = "Só o super usuário da loja, com a liberação de " +
                        "conectar o Mercado Livre, pode sincronizar anúncios.",
            });
        return Ok(await connection.StartSyncAsync(storeId, ct));
    }
}
