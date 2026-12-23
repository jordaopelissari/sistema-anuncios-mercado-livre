using Microsoft.AspNetCore.Mvc;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Controllers.V1;

[ApiController]
[Route("api/v1/post-sale")]
public sealed class PostSaleController(
    IPostSaleService postSale,
    IPermissionService permissions) : ControllerBase
{
    private string Username =>
        User.FindFirst("preferred_username")?.Value
        ?? User.Identity?.Name ?? "";

    private async Task<bool> CanAnswerAsync(
        Guid companyId, CancellationToken ct)
    {
        if (ControllerUtil.IsPlatformAdmin(User)) return true;
        var caller = await permissions.GetPermissionAsync(
            companyId, Username, ct);
        return caller is { CanAnswerQuestions: true };
    }

    private IActionResult Forbidden() => StatusCode(403, new
    {
        error = "Sem liberação para responder no pós-venda. " +
                "A liberação é a mesma de responder perguntas.",
        code = "forbidden",
    });

    [HttpGet("conversations")]
    public async Task<IActionResult> List(
        [FromQuery(Name = "store_id")] Guid storeId,
        [FromQuery] string search = "",
        [FromQuery] string filter = "all",
        [FromQuery] int offset = 0,
        [FromQuery] int limit = 30,
        CancellationToken ct = default)
    {
        if (!await CanAnswerAsync(storeId, ct)) return Forbidden();
        var result = await postSale.ListAsync(
            storeId, search, filter, Math.Max(0, offset),
            Math.Clamp(limit, 1, 100), ct);
        return Ok(result);
    }

    [HttpGet("conversations/{id:guid}")]
    public async Task<IActionResult> Get(
        Guid id,
        [FromQuery(Name = "store_id")] Guid storeId,
        CancellationToken ct = default)
    {
        if (!await CanAnswerAsync(storeId, ct)) return Forbidden();
        var result = await postSale.GetAsync(
            id, storeId, ControllerUtil.AllowedStoreIds(this), ct);
        return Ok(result);
    }

    [HttpPost("conversations/{id:guid}/refresh")]
    public async Task<IActionResult> Refresh(
        Guid id,
        [FromQuery(Name = "store_id")] Guid storeId,
        CancellationToken ct = default)
    {
        if (!await CanAnswerAsync(storeId, ct)) return Forbidden();
        var result = await postSale.RefreshAsync(
            id, storeId, ControllerUtil.AllowedStoreIds(this), ct);
        return Ok(result);
    }

    [HttpPost("conversations/{id:guid}/messages")]
    public async Task<IActionResult> Send(
        Guid id, [FromBody] SendPostSaleMessageDto dto,
        CancellationToken ct = default)
    {
        if (!await CanAnswerAsync(dto.CompanyId, ct))
            return Forbidden();
        var message = await postSale.SendAsync(
            id, Username, dto,
            ControllerUtil.AllowedStoreIds(this), ct);
        return Ok(message);
    }

    [HttpPost("messages/{id:guid}/retry")]
    public async Task<IActionResult> Retry(
        Guid id,
        [FromQuery(Name = "store_id")] Guid storeId,
        CancellationToken ct = default)
    {
        if (!await CanAnswerAsync(storeId, ct)) return Forbidden();
        var message = await postSale.RetryAsync(
            id, storeId, Username,
            ControllerUtil.AllowedStoreIds(this), ct);
        return Ok(message);
    }
}
