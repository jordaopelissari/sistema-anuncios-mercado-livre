using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using FarolMl.Domain;
using FarolMl.Api.Middlewares;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Controllers.V1;

[ApiController]
[Route("api/v1/settings")]
public sealed class SettingsController(ISettingsService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<object>> Get(
        [FromQuery(Name = "store_id")] Guid storeId = default, CancellationToken ct = default)
    {
        var settings = await service.GetAsync(storeId, ct);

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
            AdTemplateHtml = ControllerUtil.Str(body, "ad_template_html", 200000),
            CompanyId = ControllerUtil.Guid(body, "store_id"),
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

        if (dto.SentFields.Contains("photo_limit_max")
            && !ControllerUtil.IsPlatformAdmin(User))
            throw new AppException(
                "O teto de fotos por anúncio só pode ser alterado pelo " +
                "admin da plataforma.");
        return await service.UpdateAsync(
            dto, ControllerUtil.IsPlatformAdmin(User),
            ControllerUtil.Username(User), ct);
    }
}
