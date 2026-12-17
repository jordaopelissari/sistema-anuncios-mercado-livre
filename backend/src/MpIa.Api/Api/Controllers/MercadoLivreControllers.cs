using Microsoft.AspNetCore.Mvc;
using MpIa.Domain;

namespace MpIa.Api.Controllers;

// Mercado Livre MVP surface: catalog sheets, price queues, buyer
// questions and per-user preferences. Everything answers from the
// integration selected by MercadoLivre:UseLocalIntegration — local/mock
// by default, the real API when the switch is off.

/// <summary>Catalog sheet search for the new-product flow.</summary>
[ApiController]
[Route("api/catalog")]
public sealed class CatalogController(
    IMercadoLivreIntegrationService integration) : ControllerBase
{
    [HttpGet("sheets")]
    public async Task<IActionResult> Sheets(
        [FromQuery] string storeId = "",
        [FromQuery] string q = "",
        [FromQuery] int offset = 0,
        [FromQuery] int limit = 5,
        CancellationToken ct = default)
    {
        // storeId scopes the per-company API rate limit: one store's
        // searches never flood the shared application quota.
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

/// <summary>Price queues: catalog dispute + own-ad review.</summary>
[ApiController]
[Route("api/prices")]
public sealed class PriceQueuesController(IPriceService prices) : ControllerBase
{
    [HttpGet("queues")]
    public async Task<IActionResult> Queues(
        [FromQuery] string storeId, CancellationToken ct)
    {
        var queues = await prices.GetPriceQueuesAsync(storeId, ct);
        return Ok(queues);
    }
}

/// <summary>Buyer questions inbox. Answering and using the AI
/// suggestion are separate grants (can_answer_questions /
/// can_use_answer_suggestion), checked here on the server — the front
/// only hides what the user cannot do. The suggestion never sends by
/// itself: a human reads, edits and approves the exact text.</summary>
[ApiController]
[Route("api/questions")]
public sealed class QuestionsController(
    IQuestionService questions,
    IUserRepository users) : ControllerBase
{
    private string Username =>
        User.FindFirst("preferred_username")?.Value
        ?? User.Identity?.Name ?? "";

    private async Task<UserPermission?> CallerPermissionAsync(
        string companyId, CancellationToken ct)
    {
        var all = await users.ListPermissionsAsync(companyId, ct);
        return all.FirstOrDefault(u => u.Username == Username);
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string storeId,
        [FromQuery] string status = "all",
        [FromQuery] int offset = 0,
        [FromQuery] int limit = 20,
        CancellationToken ct = default)
    {
        var result = await questions.ListAsync(
            storeId, status, Math.Max(0, offset),
            Math.Clamp(limit, 1, 100), ct);
        return Ok(result);
    }

    [HttpGet("history")]
    public async Task<IActionResult> History(
        [FromQuery] string storeId,
        [FromQuery] int adId,
        [FromQuery] string buyer = "",
        CancellationToken ct = default)
    {
        var history = await questions.HistoryAsync(storeId, adId, buyer, ct);
        return Ok(new { questions = history });
    }

    [HttpPost("{id:int}/answer")]
    public async Task<IActionResult> Answer(
        int id, [FromBody] AnswerQuestionDto dto, CancellationToken ct)
    {
        var caller = await CallerPermissionAsync(dto.CompanyId, ct);
        if (caller is null || !caller.CanAnswerQuestions)
            return StatusCode(403, new
            {
                error = "Sem liberação para responder perguntas.",
            });
        if (dto.Source == "ai_suggestion" && !caller.CanUseAnswerSuggestion)
            return StatusCode(403, new
            {
                error = "Sem liberação para usar a sugestão de resposta.",
            });
        var answered = await questions.AnswerAsync(id, Username, dto, ct);
        return Ok(answered);
    }

    [HttpPost("{id:int}/suggestion")]
    public async Task<IActionResult> Suggestion(
        int id, [FromQuery] string storeId, CancellationToken ct)
    {
        var caller = await CallerPermissionAsync(storeId, ct);
        if (caller is null || !caller.CanUseAnswerSuggestion)
            return StatusCode(403, new
            {
                error = "Sem liberação para usar a sugestão de resposta.",
            });
        var suggestion = await questions.SuggestAnswerAsync(id, ct);
        return Ok(suggestion);
    }
}

/// <summary>Per-user UI preferences (e.g. the catalog-dispute popup
/// "não mostrar de novo"), persisted per user in the backend.</summary>
[ApiController]
[Route("api/preferences")]
public sealed class PreferencesController(
    IUserPreferenceService preferences) : ControllerBase
{
    private string Username =>
        User.FindFirst("preferred_username")?.Value
        ?? User.Identity?.Name ?? "";

    [HttpGet("{key}")]
    public async Task<IActionResult> Get(
        string key, [FromQuery] string storeId, CancellationToken ct)
    {
        var value = await preferences.GetAsync(storeId, Username, key, ct);
        return Ok(new UserPreferenceDto(key, value));
    }

    [HttpPut("{key}")]
    public async Task<IActionResult> Put(
        string key, [FromBody] UserPreferenceDto dto,
        [FromQuery] string storeId, CancellationToken ct)
    {
        await preferences.SetAsync(storeId, Username, key, dto.Value, ct);
        return Ok(new UserPreferenceDto(key, dto.Value));
    }
}
