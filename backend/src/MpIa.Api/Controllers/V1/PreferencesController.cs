using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MpIa.Domain;
using MpIa.Api.Middlewares;
using MpIa.Domain.Interfaces;

namespace MpIa.Api.Controllers.V1;

[ApiController]
[Route("api/v1/preferences")]
public sealed class PreferencesController(
    IUserPreferenceService preferences) : ControllerBase
{
    private string Username =>
        User.FindFirst("preferred_username")?.Value
        ?? User.Identity?.Name ?? "";

    [HttpGet("{key}")]
    public async Task<IActionResult> Get(
        string key, [FromQuery(Name = "store_id")] string storeId, CancellationToken ct)
    {
        var value = await preferences.GetAsync(storeId, Username, key, ct);
        return Ok(new UserPreferenceResponseDto(key, value));
    }

    [HttpPut("{key}")]
    public async Task<IActionResult> Put(
        string key, [FromBody] UserPreferenceResponseDto dto,
        [FromQuery(Name = "store_id")] string storeId, CancellationToken ct)
    {
        await preferences.SetAsync(storeId, Username, key, dto.Value, ct);
        return Ok(new UserPreferenceResponseDto(key, dto.Value));
    }
}
