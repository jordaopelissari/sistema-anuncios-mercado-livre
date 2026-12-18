using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MpIa.Api.Api.Controllers;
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
    IMercadoLivreIntegrationService integration,
    IUserRepository users) : ControllerBase
{
    [HttpGet("sheets")]
    public async Task<IActionResult> Sheets(
        [FromQuery] string storeId = "",
        [FromQuery] string q = "",
        [FromQuery] int offset = 0,
        [FromQuery] int limit = 5,
        CancellationToken ct = default)
    {
        // Catalog dispute is a medium-plan function: the server
        // refuses above the plan, the screen only shows the lock.
        var username = ControllerUtil.Username(User);
        if (storeId.Length > 0 && username.Length > 0
            && !ControllerUtil.IsPlatformAdmin(User))
        {
            var caller = (await users.ListPermissionsAsync(storeId, ct))
                .FirstOrDefault(u => u.Username == username);
            if (caller is null || !caller.CanUseCatalogDispute)
                return StatusCode(403, new
                {
                    error = "A disputa de catálogo entra no plano Médio — suba de plano para usar.",
                });
        }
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

/// <summary>Store connection (OAuth), status, disconnect and manual
/// import. Only the company's super user with the connect release
/// (can_connect_mercado_livre) connects/disconnects/imports; the
/// platform admin can too. Status is readable by the company's users.
/// No token ever leaves the backend.</summary>
[ApiController]
[Route("api/ml/connection")]
public sealed class MercadoLivreConnectionController(
    IMercadoLivreConnectionService connection,
    ICompanyRepository companies,
    IUserRepository users) : ControllerBase
{
    private string Username =>
        User.FindFirst("preferred_username")?.Value
        ?? User.Identity?.Name ?? "";

    private async Task<bool> CanManageAsync(
        string companyId, CancellationToken ct)
    {
        if (User.IsInRole("admin")) return true;
        var company = await companies.GetAsync(companyId, ct);
        if (company is null || company.SuperUserUsername != Username)
            return false;
        var permissions = await users.ListPermissionsAsync(companyId, ct);
        var caller = permissions.FirstOrDefault(u => u.Username == Username);
        return caller is { CanConnectMercadoLivre: true };
    }

    [HttpGet]
    public async Task<IActionResult> Status(
        [FromQuery] string storeId, CancellationToken ct) =>
        Ok(await connection.GetStatusAsync(storeId, ct));

    [HttpPost("start")]
    public async Task<IActionResult> Start(
        [FromQuery] string storeId, CancellationToken ct)
    {
        if (!await CanManageAsync(storeId, ct))
            return StatusCode(403, new
            {
                error = "Só o super usuário da loja, com a liberação de " +
                        "conectar o Mercado Livre, pode conectar a conta.",
            });
        return Ok(new MlConnectStartDto(
            connection.BuildAuthorizationUrl(storeId, Username)));
    }

    [HttpPost("disconnect")]
    public async Task<IActionResult> Disconnect(
        [FromQuery] string storeId, CancellationToken ct)
    {
        if (!await CanManageAsync(storeId, ct))
            return StatusCode(403, new
            {
                error = "Só o super usuário da loja, com a liberação de " +
                        "conectar o Mercado Livre, pode desconectar a conta.",
            });
        await connection.DisconnectAsync(storeId, ct);
        return Ok(await connection.GetStatusAsync(storeId, ct));
    }

    [HttpPost("import")]
    public async Task<IActionResult> Import(
        [FromQuery] string storeId, CancellationToken ct)
    {
        if (!await CanManageAsync(storeId, ct))
            return StatusCode(403, new
            {
                error = "Só o super usuário da loja, com a liberação de " +
                        "conectar o Mercado Livre, pode importar anúncios.",
            });
        return Ok(await connection.StartImportAsync(storeId, ct));
    }
}

/// <summary>Public Mercado Livre endpoints: the OAuth callback and the
/// webhook receiver. Both are anonymous by necessity (the caller is
/// Mercado Livre, not a logged user) and exempt from antiforgery.
/// Safety: the callback trusts only the signed state; the webhook
/// content is never trusted — data is re-read from the API with the
/// store's token during asynchronous processing.</summary>
[ApiController]
[Route("api/ml")]
[Microsoft.AspNetCore.Authorization.AllowAnonymous]
[IgnoreAntiforgeryToken]
public sealed class MercadoLivrePublicController(
    IMercadoLivreConnectionService connection,
    IConfiguration config) : ControllerBase
{
    /// <summary>OAuth redirect target registered in the DevCenter.
    /// Exchanges the code and sends the browser back to the panel.</summary>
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
            await connection.HandleCallbackAsync(code, state, ct);
            return Redirect(front + "/?ml=conectado");
        }
        catch (AppException ex)
        {
            return Redirect(front + "/?ml=erro&motivo=" +
                Uri.EscapeDataString(ex.Message));
        }
    }

    /// <summary>Webhook receiver: stores (deduplicated) and answers
    /// 200 fast — processing is asynchronous, per company isolated.</summary>
    [HttpPost("webhook")]
    // Flood ceiling only (600/min per IP by default): a tight limit
    // here would refuse legit ML deliveries and can deactivate the
    // topic for the whole application. Payload cap is generous —
    // real notifications are a few hundred bytes.
    [EnableRateLimiting(SecurityHardening.Webhook)]
    [RequestSizeLimit(1024 * 1024)]
    public async Task<IActionResult> Webhook(CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body);
        var payload = await reader.ReadToEndAsync(ct);
        await connection.ReceiveWebhookAsync(payload, ct);
        return Ok(new { ok = true });
    }
}
