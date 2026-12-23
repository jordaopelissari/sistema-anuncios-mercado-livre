using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using FarolMl.Domain;
using FarolMl.Api.Middlewares;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Controllers.V1;

[ApiController]
public sealed class ReportsController(IReportService service) : ControllerBase
{

    [HttpGet("api/v1/reports/dispatch-today")]
    public async Task<DispatchTodayResponseDto> DispatchToday(
        [FromQuery(Name = "store_id")] Guid storeId,
        CancellationToken ct = default) =>
        await service.GetDispatchTodayAsync(storeId, ct);

    [HttpGet("api/v1/reports/sales-status")]
    public async Task<SalesStatusResponseDto> SalesStatus(
        [FromQuery(Name = "store_id")] Guid storeId,
        [FromQuery] int days = 30,
        CancellationToken ct = default) =>
        await service.GetSalesStatusAsync(
            storeId, Math.Clamp(days, 1, 90), ct);

    [HttpGet("api/v1/reports")]
    public async Task<ReportResponseDto> Report(
        [FromQuery(Name = "store_id")] Guid storeId,
        [FromQuery] string report,
        [FromQuery] string sort = "",
        [FromQuery] int offset = 0,
        [FromQuery] int limit = 10,
        CancellationToken ct = default) =>
        await service.GetReportAdsAsync(storeId, report, sort,
            Math.Clamp(offset, 0, 100000), Math.Clamp(limit, 1, 1000), ct);

    [HttpGet("api/v1/republish/queue")]
    public async Task<ReportResponseDto> Queue(
        [FromQuery(Name = "store_id")] Guid storeId,
        [FromQuery] string sort = "",
        [FromQuery] int offset = 0,
        [FromQuery] int limit = 10,
        CancellationToken ct = default) =>
        await service.GetRepublishQueueAsync(storeId, sort,
            Math.Clamp(offset, 0, 100000), Math.Clamp(limit, 1, 1000), ct);

    [HttpGet("api/v1/republish/count")]
    public async Task<ActionResult<object>> Count(
        [FromQuery(Name = "store_id")] Guid storeId, CancellationToken ct)
    {
        var count = await service.GetRepublishCountAsync(storeId, ct);
        return Ok(new { count });
    }

    [HttpPost("api/v1/republish")]
    public async Task<RepublishResponseDto> Republish(
        [FromBody] JsonElement body, CancellationToken ct)
    {
        var companyId = ControllerUtil.Guid(body, "store_id");
        if (companyId == Guid.Empty)
            throw new AppException("Campo 'store_id' é obrigatório.");
        if (!body.TryGetProperty("ids", out var list)
            || list.ValueKind != JsonValueKind.Array)
            throw new AppException("Nenhum anúncio enviado.");
        if (list.GetArrayLength() > 500)
            throw new AppException("Envie de 1 a 500 anúncios por vez.");
        var ids = list.EnumerateArray()
            .Select(e => ControllerUtil.GuidValue(e, "ids")).ToList();
        return await service.RepublishAdsWithNewIdentityAsync(companyId, ids, ct);
    }
}
