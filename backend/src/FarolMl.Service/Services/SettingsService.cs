using Microsoft.Extensions.Configuration;
using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.Services;

public sealed class SettingsService(
    ISettingsRepository settings,
    ICompanyRepository companies,
    IPermissionService permissions,
    ICacheService cache,
    IConfiguration config) : ISettingsService
{
    public async Task<SettingsResponseDto> GetAsync(Guid companyId, CancellationToken ct = default)
    {
        var cfg = await cache.GetOrCreateAsync(CacheService.SettingsKey, async () =>
        {
            var current = await settings.GetAsync(ct);
            if (current is null)
            {
                await settings.EnsureAsync(ct);
                current = await settings.GetAsync(ct) ?? new SettingsDto { Id = SeedIds.SettingsId };
            }
            return current;
        }, TimeSpan.FromMinutes(10), ct);

        var company = companyId == Guid.Empty ? null : await companies.GetAsync(companyId, ct);
        return new SettingsResponseDto(
            cfg.InitialRegistrationField,
            cfg.Appearance,
            new AdTemplateDto(cfg.TemplateActive, cfg.TemplateHtml, cfg.TemplateVersion),
            cfg.SaleFeePercent,
            company?.PhotosPerAdLimit ?? 50,
            company?.MaxPhotosLimit ?? 50,
            company?.AiConfidenceIndex ?? 0.65,
            new PaginationDto(
                cfg.ItemsPerPage,
                cfg.ItemsPerPagePrices,
                cfg.ItemsPerPageReports,
                cfg.ItemsPerPageRepublish,
                cfg.ItemsPerPageCatalog),
            new MlRateLimitsDto(
                cfg.MlRequestsPerSecondPerCompany,
                cfg.MlMaxConcurrentPerCompany,
                cfg.MlMaxConcurrentRequests,
                config.GetValue(
                    "MercadoLivre:MaxRequestsPerSecondPerCompany", 2.0),
                config.GetValue(
                    "MercadoLivre:MaxConcurrentRequestsPerCompany", 2),
                config.GetValue(
                    "MercadoLivre:MaxConcurrentRequests", 4)));
    }

    private static readonly string[] GlobalFields =
    [
        "cadastro_start_field", "appearance", "page_size",
        "price_page_size", "report_page_size", "republish_page_size",
        "catalog_page_size", "sales_fee_percent", "ad_template_enabled",
        "ad_template_html", "ml_requests_per_second_per_company",
        "ml_max_concurrent_per_company", "ml_max_concurrent_requests",
        "photo_limit_max", "ml_requests_per_second_override",
        "ml_max_concurrent_override",
    ];

    public async Task<UpdateSettingsResponseDto> UpdateAsync(
        UpdateSettingsDto dto, bool isPlatformAdmin, string username,
        CancellationToken ct = default)
    {
        if (!isPlatformAdmin && dto.SentFields.Overlaps(GlobalFields))
            throw new AppException(
                "Estas configurações são globais da plataforma e só " +
                "podem ser alteradas pelo admin da plataforma.",
                "forbidden", 403);
        if (!isPlatformAdmin
            && (dto.SentFields.Contains("photo_limit_per_ad")
                || dto.SentFields.Contains("ai_confidence_threshold")))
        {
            var caller = dto.CompanyId == Guid.Empty
                ? null
                : await permissions.GetPermissionAsync(
                    dto.CompanyId, username, ct);
            if (dto.SentFields.Contains("photo_limit_per_ad")
                && caller is not { CanEditPhotoLimit: true })
                throw new AppException(
                    "Sem liberação para alterar o limite de fotos.",
                    "forbidden", 403);
            if (dto.SentFields.Contains("ai_confidence_threshold")
                && caller is not { CanEditAiIndex: true })
                throw new AppException(
                    "Sem liberação para alterar o acerto mínimo da IA.",
                    "forbidden", 403);
        }
        var cfg = await settings.GetAsync(ct);
        if (cfg is null)
        {
            await settings.EnsureAsync(ct);
            cfg = await settings.GetAsync(ct) ?? new SettingsDto { Id = SeedIds.SettingsId };
        }
        var templateChanged = false;
        var sent = dto.SentFields;

        if (sent.Contains("cadastro_start_field"))
            cfg.InitialRegistrationField = dto.RegistrationStartField;
        if (sent.Contains("appearance"))
            cfg.Appearance = dto.Appearance;
        if (sent.Contains("page_size") && dto.PageSize is 10 or 20 or 50)
            cfg.ItemsPerPage = dto.PageSize.Value;
        if (sent.Contains("price_page_size") && dto.PricePageSize is 5 or 10 or 15)
            cfg.ItemsPerPagePrices = dto.PricePageSize.Value;
        if (sent.Contains("report_page_size") && dto.ReportPageSize is 10 or 20 or 50)
            cfg.ItemsPerPageReports = dto.ReportPageSize.Value;
        if (sent.Contains("republish_page_size") && dto.RepublishPageSize is 10 or 20 or 50)
            cfg.ItemsPerPageRepublish = dto.RepublishPageSize.Value;
        if (sent.Contains("catalog_page_size") && dto.CatalogPageSize is 5 or 10 or 15)
            cfg.ItemsPerPageCatalog = dto.CatalogPageSize.Value;
        if (sent.Contains("sales_fee_percent") && dto.SalesFeePercent is not null)
            cfg.SaleFeePercent = dto.SalesFeePercent.Value;

        if (sent.Contains("ml_requests_per_second_per_company"))
            cfg.MlRequestsPerSecondPerCompany =
                dto.MlRequestsPerSecondPerCompany is { } rps
                    ? Math.Clamp(rps, 0.1, 20.0) : null;
        if (sent.Contains("ml_max_concurrent_per_company"))
            cfg.MlMaxConcurrentPerCompany =
                dto.MlMaxConcurrentPerCompany is { } perCompany
                    ? Math.Clamp(perCompany, 1, 16) : null;
        if (sent.Contains("ml_max_concurrent_requests"))
            cfg.MlMaxConcurrentRequests =
                dto.MlMaxConcurrentRequests is { } global
                    ? Math.Clamp(global, 1, 32) : null;

        if (sent.Contains("ad_template_enabled") && dto.AdTemplateEnabled is not null
            && dto.AdTemplateEnabled.Value != cfg.TemplateActive)
        {
            cfg.TemplateActive = dto.AdTemplateEnabled.Value;
            templateChanged = true;
        }
        if (sent.Contains("ad_template_html") && dto.AdTemplateHtml != cfg.TemplateHtml)
        {
            cfg.TemplateHtml = dto.AdTemplateHtml;
            templateChanged = true;
        }
        if (templateChanged) cfg.TemplateVersion++;

        if (sent.Contains("store_id") && dto.CompanyId != Guid.Empty)
        {
            var company = await companies.GetAsync(dto.CompanyId, ct)
                ?? throw new AppException("Loja não encontrada.", "not_found", 404);
            if (sent.Contains("photo_limit_per_ad") && dto.PhotoLimitPerAd is not null)
                company.PhotosPerAdLimit = Math.Min(dto.PhotoLimitPerAd.Value, company.MaxPhotosLimit);
            if (sent.Contains("photo_limit_max") && dto.PhotoLimitMax is not null)
                company.MaxPhotosLimit = dto.PhotoLimitMax.Value;
            if (sent.Contains("ai_confidence_threshold") && dto.AiConfidenceThreshold is not null)
                company.AiConfidenceIndex = dto.AiConfidenceThreshold.Value;

            if (sent.Contains("ml_requests_per_second_override"))
                company.MlRequestsPerSecondOverride =
                    dto.MlRequestsPerSecondOverride is { } companyRps
                        ? Math.Clamp(companyRps, 0.1, 20.0) : null;
            if (sent.Contains("ml_max_concurrent_override"))
                company.MlMaxConcurrentOverride =
                    dto.MlMaxConcurrentOverride is { } companyConcurrent
                        ? Math.Clamp(companyConcurrent, 1, 16) : null;
            company.UpdatedAt = DateTime.UtcNow;
            await companies.UpdateAsync(company, ct);
            await cache.InvalidateAsync(CacheService.CompaniesKey, ct);
            await cache.InvalidateAsync(CacheService.BannerKey(company.Id), ct);
        }
        cfg.UpdatedAt = DateTime.UtcNow;
        await settings.UpdateAsync(cfg, ct);
        await cache.InvalidateAsync(CacheService.SettingsKey, ct);
        if (templateChanged && dto.CompanyId != Guid.Empty)
            await cache.InvalidateAsync(CacheService.RepublishCountKey(dto.CompanyId), ct);
        return new UpdateSettingsResponseDto(true, templateChanged, cfg.TemplateVersion);
    }
}
