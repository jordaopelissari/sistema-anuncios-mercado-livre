using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using FarolMl.Domain;
using FarolMl.Api.Middlewares;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Controllers.V1;

[ApiController]
[Route("api/v1/catalog")]
public sealed class CatalogController(
    IMercadoLivreIntegrationService integration,
    IPermissionService permissions) : ControllerBase
{
    [HttpGet("sheets")]
    public async Task<IActionResult> Sheets(
        [FromQuery(Name = "store_id")] Guid storeId = default,
        [FromQuery] string q = "",
        [FromQuery] int offset = 0,
        [FromQuery] int limit = 5,
        CancellationToken ct = default)
    {

        var username = ControllerUtil.Username(User);
        if (storeId != Guid.Empty && username.Length > 0
            && !ControllerUtil.IsPlatformAdmin(User))
        {
            var caller = await permissions.GetPermissionAsync(
                storeId, username, ct);
            if (caller is null || !caller.CanUseCatalogDispute)
                return StatusCode(403, new
                {
                    error = "A disputa de catálogo entra no plano Médio — suba de plano para usar.",
                    code = "plan_required",
                });
        }

        var result = await integration.SearchCatalogSheetsAsync(
            storeId, q, Math.Max(0, offset), Math.Clamp(limit, 1, 50), ct);
        return Ok(new
        {
            sheets = result.Sheets,
            total = result.Total,
            offset = result.Offset,
            limit = result.Limit,
            local_integration = integration.IsLocal,
        });
    }
}
