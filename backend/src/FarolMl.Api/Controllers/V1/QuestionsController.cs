using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using FarolMl.Domain;
using FarolMl.Api.Middlewares;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Controllers.V1;

[ApiController]
[Route("api/v1/questions")]
public sealed class QuestionsController(
    IQuestionService questions,
    IPermissionService permissions) : ControllerBase
{
    private string Username =>
        User.FindFirst("preferred_username")?.Value
        ?? User.Identity?.Name ?? "";

    private Task<UserPermissionDto?> CallerPermissionAsync(
        Guid companyId, CancellationToken ct) =>
        permissions.GetPermissionAsync(companyId, Username, ct);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery(Name = "store_id")] Guid storeId,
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
        [FromQuery(Name = "store_id")] Guid storeId,
        [FromQuery] Guid adId,
        [FromQuery] string buyer = "",
        CancellationToken ct = default)
    {
        var history = await questions.HistoryAsync(storeId, adId, buyer, ct);
        return Ok(new { questions = history });
    }

    [HttpPost("{id:guid}/answer")]
    public async Task<IActionResult> Answer(
        Guid id, [FromBody] AnswerQuestionDto dto, CancellationToken ct)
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
        var answered = await questions.AnswerAsync(
            id, Username, dto, ControllerUtil.AllowedStoreIds(this), ct);
        return Ok(answered);
    }

    [HttpPost("{id:guid}/suggestion")]
    public async Task<IActionResult> Suggestion(
        Guid id, [FromQuery(Name = "store_id")] Guid storeId, CancellationToken ct)
    {
        var caller = await CallerPermissionAsync(storeId, ct);
        if (caller is null || !caller.CanUseAnswerSuggestion)
            return StatusCode(403, new
            {
                error = "Sem liberação para usar a sugestão de resposta.",
            });
        var suggestion = await questions.SuggestAnswerAsync(
            id, ControllerUtil.AllowedStoreIds(this), ct);
        return Ok(suggestion);
    }
}
