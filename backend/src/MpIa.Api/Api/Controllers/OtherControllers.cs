using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MpIa.Domain;

namespace MpIa.Api.Api.Controllers;

/// <summary>Global settings (initial field, appearance, visual identity,
/// sales fee and the five paginations).</summary>
[ApiController]
[Route("api/settings")]
public sealed class SettingsController(ISettingsService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<object>> Get(
        [FromQuery] string storeId = "", CancellationToken ct = default)
    {
        var settings = await service.GetAsync(storeId, ct);
        // The Mercado Livre rate limits are platform-internal: a store
        // user (even the super user) never receives them — only the
        // platform admin's Integração screen does.
        if (!ControllerUtil.IsPlatformAdmin(User))
            settings = settings with { MlRateLimits = null };
        return Ok(new { settings });
    }

    [HttpPut]
    public async Task<UpdateSettingsResponseDto> Update(
        [FromBody] JsonElement body, CancellationToken ct)
    {
        var dto = new UpdateSettingsDto
        {
            RegistrationStartField = ControllerUtil.Str(body, "cadastro_start_field"),
            Appearance = ControllerUtil.Str(body, "appearance"),
            PageSize = ControllerUtil.Int(body, "page_size"),
            PricePageSize = ControllerUtil.Int(body, "price_page_size"),
            ReportPageSize = ControllerUtil.Int(body, "report_page_size"),
            RepublishPageSize = ControllerUtil.Int(body, "republish_page_size"),
            CatalogPageSize = ControllerUtil.Int(body, "catalog_page_size"),
            SalesFeePercent = ControllerUtil.Dec(body, "sales_fee_percent"),
            AdTemplateEnabled = ControllerUtil.Bool(body, "ad_template_enabled"),
            AdTemplateHtml = ControllerUtil.Str(body, "ad_template_html"),
            CompanyId = ControllerUtil.Str(body, "store_id"),
            PhotoLimitPerAd = ControllerUtil.Int(body, "photo_limit_per_ad"),
            PhotoLimitMax = ControllerUtil.Int(body, "photo_limit_max"),
            AiConfidenceThreshold = ControllerUtil.Double(body, "ai_confidence_threshold"),
            MlRequestsPerSecondPerCompany = ControllerUtil.Double(body, "ml_requests_per_second_per_company"),
            MlMaxConcurrentPerCompany = ControllerUtil.Int(body, "ml_max_concurrent_per_company"),
            MlMaxConcurrentRequests = ControllerUtil.Int(body, "ml_max_concurrent_requests"),
            MlRequestsPerSecondOverride = ControllerUtil.Double(body, "ml_requests_per_second_override"),
            MlMaxConcurrentOverride = ControllerUtil.Int(body, "ml_max_concurrent_override"),
            SentFields = ControllerUtil.PresentFields(body),
        };
        // API rate limits are the platform admin's call: they protect
        // the shared Mercado Livre application quota, so no store user
        // (not even a super user) may raise them.
        var rateLimitFields = new[]
        {
            "ml_requests_per_second_per_company",
            "ml_max_concurrent_per_company",
            "ml_max_concurrent_requests",
            "ml_requests_per_second_override",
            "ml_max_concurrent_override",
        };
        if (dto.SentFields.Overlaps(rateLimitFields)
            && !ControllerUtil.IsPlatformAdmin(User))
            throw new AppException(
                "Os limites de consultas ao Mercado Livre só podem ser " +
                "alterados pelo admin da plataforma.");
        // The photo ceiling (photo_limit_max) is the platform admin's
        // grant to the store; the super user only lowers the store's
        // own limit under it (photo_limit_per_ad).
        if (dto.SentFields.Contains("photo_limit_max")
            && !ControllerUtil.IsPlatformAdmin(User))
            throw new AppException(
                "O teto de fotos por anúncio só pode ser alterado pelo " +
                "admin da plataforma.");
        return await service.UpdateAsync(dto, ct);
    }
}

/// <summary>Prices: analysis, corrections and lookup by code.</summary>
[ApiController]
public sealed class PricesController(
    IPriceService service, IUserRepository users) : ControllerBase
{
    [HttpGet("api/prices/analysis")]
    public async Task<PriceAnalysisResponseDto> Analyze(
        [FromQuery] string storeId, CancellationToken ct) =>
        await service.GetPriceAnalysisAsync(storeId, ct);

    [HttpPost("api/prices/corrections")]
    public async Task<ActionResult<object>> Correct(
        [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!body.TryGetProperty("corrections", out var list)
            || list.ValueKind != JsonValueKind.Array)
            throw new AppException("Nenhuma correção enviada.");
        var corrections = list.EnumerateArray().Select(c => new PriceCorrectionDto(
            c.GetProperty("id").GetInt32(),
            c.GetProperty("price").GetDecimal())).ToList();
        var results = await service.ApplyPriceCorrectionsAsync(corrections, ct);
        return Ok(new { results });
    }

    [HttpPost("api/prices/catalog/seed")]
    public async Task<ActionResult<object>> SeedCatalog(
        [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        var companyId = ControllerUtil.Str(body, "store_id");
        if (string.IsNullOrWhiteSpace(companyId))
            throw new AppException("Campo 'storeId' é obrigatório.");
        var (added, assigned, total) = await service.SeedPriceCatalogAsync(companyId, ct);
        return Ok(new { added, assigned, total });
    }

    /// <summary>Lookup by code. SKU is basic; barcode/EAN is a
    /// medium-plan function, refused here above the plan.</summary>
    [HttpGet("api/catalog/lookup")]
    public async Task<ActionResult<LookupResponseDto>> Lookup(
        [FromQuery] string mode, [FromQuery] string code,
        [FromQuery] string storeId = "", CancellationToken ct = default)
    {
        var username = ControllerUtil.Username(User);
        if (mode != "sku" && storeId.Length > 0 && username.Length > 0
            && !ControllerUtil.IsPlatformAdmin(User))
        {
            var caller = (await users.ListPermissionsAsync(storeId, ct))
                .FirstOrDefault(u => u.Username == username);
            if (caller is null || !caller.CanUseBarcodeLookup)
                return StatusCode(403, new
                {
                    error = "O cadastro por código de barras/EAN entra no plano Médio — suba de plano para usar.",
                });
        }
        return await service.LookupByCodeAsync(mode, code, ct);
    }
}

/// <summary>Paginated reports and bulk republish.</summary>
[ApiController]
public sealed class ReportsController(IReportService service) : ControllerBase
{
    /// <summary>
    /// ONE page of ONE report of ONE company (open, published, paused,
    /// finished, sales), server-side paginated with offset + limit. The
    /// PDF/Excel export calls this same route with offset 0 and a limit
    /// covering the whole report — the export ALWAYS takes everything,
    /// never just the page on screen.
    /// </summary>
    [HttpGet("api/reports")]
    public async Task<ReportResponseDto> Report(
        [FromQuery] string storeId,
        [FromQuery] string report,
        [FromQuery] string sort = "",
        [FromQuery] int offset = 0,
        [FromQuery] int limit = 10,
        CancellationToken ct = default) =>
        await service.GetReportAdsAsync(storeId, report, sort,
            Math.Clamp(offset, 0, 100000), Math.Clamp(limit, 1, 1000), ct);

    [HttpGet("api/republish/queue")]
    public async Task<ReportResponseDto> Queue(
        [FromQuery] string storeId,
        [FromQuery] string sort = "",
        [FromQuery] int offset = 0,
        [FromQuery] int limit = 10,
        CancellationToken ct = default) =>
        await service.GetRepublishQueueAsync(storeId, sort,
            Math.Clamp(offset, 0, 100000), Math.Clamp(limit, 1, 1000), ct);

    [HttpGet("api/republish/count")]
    public async Task<ActionResult<object>> Count(
        [FromQuery] string storeId, CancellationToken ct)
    {
        var count = await service.GetRepublishCountAsync(storeId, ct);
        return Ok(new { count });
    }

    [HttpPost("api/republish")]
    public async Task<RepublishResponseDto> Republish(
        [FromBody] JsonElement body, CancellationToken ct)
    {
        var companyId = ControllerUtil.Str(body, "store_id");
        if (string.IsNullOrWhiteSpace(companyId))
            throw new AppException("Campo 'storeId' é obrigatório.");
        if (!body.TryGetProperty("ids", out var list)
            || list.ValueKind != JsonValueKind.Array)
            throw new AppException("Nenhum anúncio enviado.");
        var ids = list.EnumerateArray().Select(e => e.GetInt32()).ToList();
        return await service.RepublishAdsWithNewIdentityAsync(companyId, ids, ct);
    }
}

/// <summary>Platform status (integration screen) and counts.
/// PLATFORM ADMIN ONLY: where the backend is, Keycloak/Redis status
/// and platform counts are internal configuration — a store user,
/// even the super user, gets 403 here, not just a hidden screen.</summary>
[ApiController]
[Route("api/system")]
public sealed class SystemController(ISystemService service) : ControllerBase
{
    /// <summary>Environment configuration: API base URL, Keycloak and cache.</summary>
    [HttpGet("integration")]
    public ActionResult<IntegrationDto> Integration()
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        return service.GetIntegration();
    }

    /// <summary>Health dialog: database, auth, antiforgery, cache, ML and AI.</summary>
    [HttpGet("status")]
    public async Task<ActionResult<StatusResponseDto>> Status(CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        return await service.GetStatusAsync(ct);
    }

    [HttpGet("counts")]
    public async Task<ActionResult<CountsDto>> Counts(CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        return await service.GetCountsAsync(ct);
    }

    /// <summary>Current platform counts (the seed runs when the database comes up).</summary>
    [HttpGet("seed-platform")]
    public async Task<ActionResult<object>> SeedPlatform(CancellationToken ct)
    {
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        var (companies, users, ads) = await service.SeedPlatformAsync(ct);
        return Ok(new { stores = companies, users, ads });
    }
}

/// <summary>Files the BACKEND sends (banner logo, example photos).
/// The front never writes a file — it is public on purpose, like a
/// site's images.</summary>
[ApiController]
[Route("api/files")]
public sealed class FilesController(IFileRepository files) : ControllerBase
{
    [HttpGet("{**key}")]
    [Microsoft.AspNetCore.Authorization.AllowAnonymous]
    [EnableRateLimiting(SecurityHardening.PublicRead)]
    public async Task<IActionResult> Get(string key, CancellationToken ct)
    {
        var file = await files.GetAsync(key, ct);
        if (file is null) return NotFound();
        var bytes = Convert.FromBase64String(file.ContentBase64);
        return File(bytes, file.MimeType);
    }
}

/// <summary>Cataloging AI (identification by photo/SKU).</summary>
[ApiController]
[Route("api/ai")]
public sealed class AiController(
    ICatalogAiService ai, IUserRepository users) : ControllerBase
{
    /// <summary>Photo identification is AI — complete plan only,
    /// refused here above the plan (SKU identification stays basic).</summary>
    [HttpPost("identify")]
    public async Task<ActionResult<IdentifyResponseDto>> Identify(
        [FromBody] JsonElement body, CancellationToken ct)
    {
        var photoKey = ControllerUtil.Str(body, "foto_key");
        var sku = ControllerUtil.Str(body, "sku");
        var storeId = ControllerUtil.Str(body, "store_id");
        var username = ControllerUtil.Username(User);
        if (photoKey.Length > 0 && storeId.Length > 0
            && username.Length > 0
            && !ControllerUtil.IsPlatformAdmin(User))
        {
            var caller = (await users.ListPermissionsAsync(storeId, ct))
                .FirstOrDefault(u => u.Username == username);
            if (caller is null || !caller.CanUseAiPhoto)
                return StatusCode(403, new
                {
                    error = "O cadastro por foto com IA entra no plano Completo — suba de plano para usar.",
                });
        }
        var result = await ai.IdentifyAsync(photoKey, sku);
        return new IdentifyResponseDto(
            result.Title, result.Confidence, result.NeedsSecondOpinion,
            result.PartNumber, result.Oem, result.Note);
    }
}
