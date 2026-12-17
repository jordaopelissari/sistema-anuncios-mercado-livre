using Microsoft.Extensions.Configuration;
using MpIa.Domain;

namespace MpIa.Service;

/// <summary>Global settings + per-company limits.</summary>
public sealed class SettingsService(
    ISettingsRepository settings,
    ICompanyRepository companies,
    CacheService cache,
    IConfiguration config) : ISettingsService
{
    public async Task<SettingsDto> GetAsync(string companyId, CancellationToken ct = default)
    {
        var cfg = await cache.GetOrCreateAsync(CacheService.SettingsKey, async () =>
        {
            var current = await settings.GetAsync(ct);
            if (current is null)
            {
                await settings.EnsureAsync(ct);
                current = await settings.GetAsync(ct) ?? new Settings { Id = 1 };
            }
            return current;
        }, TimeSpan.FromMinutes(10), ct);

        var company = companyId.Length == 0 ? null : await companies.GetAsync(companyId, ct);
        return new SettingsDto(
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

    public async Task<UpdateSettingsResponseDto> UpdateAsync(
        UpdateSettingsDto dto, CancellationToken ct = default)
    {
        var cfg = await settings.GetAsync(ct);
        if (cfg is null)
        {
            await settings.EnsureAsync(ct);
            cfg = await settings.GetAsync(ct) ?? new Settings { Id = 1 };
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

        // Mercado Livre API rate limits (platform admin only — the
        // controller refuses these fields for anyone else). Null clears
        // back to the appsettings default.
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

        // Visual identity: the backend validates whether it CHANGED.
        // Changed (HTML or the toggle) → the version goes up and the
        // response warns: already-published ads are marked stale
        // (template_outdated).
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

        if (sent.Contains("store_id") && dto.CompanyId.Length > 0)
        {
            var company = await companies.GetAsync(dto.CompanyId, ct)
                ?? throw new AppException($"Loja '{dto.CompanyId}' não encontrada.");
            if (sent.Contains("photo_limit_per_ad") && dto.PhotoLimitPerAd is not null)
                company.PhotosPerAdLimit = Math.Min(dto.PhotoLimitPerAd.Value, company.MaxPhotosLimit);
            if (sent.Contains("photo_limit_max") && dto.PhotoLimitMax is not null)
                company.MaxPhotosLimit = dto.PhotoLimitMax.Value;
            if (sent.Contains("ai_confidence_threshold") && dto.AiConfidenceThreshold is not null)
                company.AiConfidenceIndex = dto.AiConfidenceThreshold.Value;
            // Per-company rate-limit override (platform admin only).
            // Null clears back to the platform default for this store.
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
        if (templateChanged && dto.CompanyId.Length > 0)
            await cache.InvalidateAsync(CacheService.RepublishCountKey(dto.CompanyId), ct);
        return new UpdateSettingsResponseDto(true, templateChanged, cfg.TemplateVersion);
    }
}
