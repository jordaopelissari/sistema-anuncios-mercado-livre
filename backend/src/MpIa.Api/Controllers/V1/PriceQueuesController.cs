using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MpIa.Domain;
using MpIa.Api.Middlewares;
using MpIa.Domain.Interfaces;

namespace MpIa.Api.Controllers.V1;

[ApiController]
[Route("api/v1/prices")]
public sealed class PriceQueuesController(IPriceService prices) : ControllerBase
{
    [HttpGet("queues")]
    public async Task<IActionResult> Queues(
        [FromQuery(Name = "store_id")] string storeId, CancellationToken ct)
    {
        var queues = await prices.GetPriceQueuesAsync(storeId, ct);
        return Ok(queues);
    }
}
