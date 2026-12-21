using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using FarolMl.Domain;
using FarolMl.Api.Filters;
using FarolMl.Api.Middlewares;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Controllers.V1;

[ApiController]
public sealed class PricesController(
    IPriceService service, IPermissionService permissions) : ControllerBase
{
    [HttpGet("api/v1/prices/analysis")]
    public async Task<PriceAnalysisResponseDto> Analyze(
        [FromQuery(Name = "store_id")] Guid storeId, CancellationToken ct) =>
        await service.GetPriceAnalysisAsync(storeId, ct);

    [HttpPost("api/v1/prices/corrections")]
    public async Task<ActionResult<object>> Correct(
        [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!body.TryGetProperty("corrections", out var list)
            || list.ValueKind != JsonValueKind.Array)
            throw new AppException("Nenhuma correção enviada.");
        if (list.GetArrayLength() > 50)
            throw new AppException("Envie de 1 a 50 correções por vez.");
        var corrections = list.EnumerateArray().Select(c =>
            new PriceCorrectionDto(
                ControllerUtil.GuidValue(
                    ControllerUtil.RequiredField(c, "id"), "id"),
                ControllerUtil.DecValue(
                    ControllerUtil.RequiredField(c, "price"), "price")))
            .ToList();
        var results = await service.ApplyPriceCorrectionsAsync(
            corrections, ControllerUtil.AllowedStoreIds(this), ct);
        return Ok(new { results });
    }

    [HttpPost("api/v1/prices/catalog/seed")]
    [SeedOnly]
    public async Task<ActionResult<object>> SeedCatalog(
        [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        var companyId = ControllerUtil.Guid(body, "store_id");
        if (companyId == Guid.Empty)
            throw new AppException("Campo 'store_id' é obrigatório.");
        var (added, assigned, total) = await service.SeedPriceCatalogAsync(companyId, ct);
        return Ok(new { added, assigned, total });
    }

    [HttpGet("api/v1/catalog/lookup")]
    public async Task<ActionResult<LookupResponseDto>> Lookup(
        [FromQuery] string mode, [FromQuery] string code,
        [FromQuery(Name = "store_id")] Guid storeId = default, CancellationToken ct = default)
    {
        var username = ControllerUtil.Username(User);
        if (mode != "sku" && storeId != Guid.Empty && username.Length > 0
            && !ControllerUtil.IsPlatformAdmin(User))
        {
            var caller = await permissions.GetPermissionAsync(
                storeId, username, ct);
            if (caller is null || !caller.CanUseBarcodeLookup)
                return StatusCode(403, new
                {
                    error = "O cadastro por código de barras/EAN entra no plano Médio — suba de plano para usar.",
                    code = "plan_required",
                });
        }
        return await service.LookupByCodeAsync(mode, code, ct);
    }
}
