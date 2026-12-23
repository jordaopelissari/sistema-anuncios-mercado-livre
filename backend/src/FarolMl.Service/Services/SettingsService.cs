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
    private static readonly string[] MerchantFields =
    [
        "cadastro_start_field", "appearance", "page_size",
        "price_page_size", "report_page_size", "republish_page_size",
        "catalog_page_size", "sales_fee_percent", "ad_template_enabled",
        "ad_template_html",
    ];

    private static readonly string[] ManagerFields =
    [
        "cadastro_start_field", "appearance", "page_size",
        "price_page_size", "report_page_size", "republish_page_size",
        "catalog_page_size",
    ];

    private static readonly string[] PlatformFields =
    [
        "ml_requests_per_second_per_company",
        "ml_max_concurrent_per_company", "ml_max_concurrent_requests",
    ];

    private static readonly string[] AdminCompanyFields =
    [
        "photo_limit_max", "ml_requests_per_second_override",
        "ml_max_concurrent_override",
    ];

    private static readonly string[] CompanyFields =
    [
        "photo_limit_per_ad", "ai_confidence_threshold",
    ];

    public async Task<SettingsResponseDto> GetAsync(Guid companyId, CancellationToken ct = default)
    {
        var cfg = await GetGlobalAsync(ct);
        var company = companyId == Guid.Empty
            ? null
            : await companies.GetAsync(companyId, ct);
        IMerchantSettings merchant = company is null ? cfg : company;
        return new SettingsResponseDto(
            merchant.InitialRegistrationField,
            merchant.Appearance,
            new AdTemplateDto(
                merchant.TemplateActive, merchant.TemplateHtml,
                merchant.TemplateVersion),
            merchant.SaleFeePercent,
            company?.PhotosPerAdLimit ?? 50,
            company?.MaxPhotosLimit ?? 50,
            company?.AiConfidenceIndex ?? 0.65,
            new PaginationDto(
                merchant.ItemsPerPage,
                merchant.ItemsPerPagePrices,
                merchant.ItemsPerPageReports,
                merchant.ItemsPerPageRepublish,
                merchant.ItemsPerPageCatalog),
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
        UpdateSettingsDto dto, bool isPlatformAdmin, string username,
        CancellationToken ct = default)
    {
        var sent = dto.SentFields;
        if (!isPlatformAdmin && sent.Overlaps(PlatformFields))
            throw new AppException(
                "Os limites de consultas ao Mercado Livre só podem ser " +
                "alterados pelo admin da plataforma.",
                "forbidden", 403);
        if (!isPlatformAdmin && sent.Overlaps(AdminCompanyFields))
            throw new AppException(
                "Estes limites da loja só podem ser alterados pelo " +
                "admin da plataforma.",
                "forbidden", 403);

        var company = await LoadCompanyAsync(dto, sent, ct);
        if (company is null
            && sent.Overlaps(MerchantFields.Concat(CompanyFields)
                .Concat(AdminCompanyFields))
            && (!isPlatformAdmin || sent.Overlaps(CompanyFields)
                || sent.Overlaps(AdminCompanyFields)))
            throw new AppException(
                "Informe a loja para alterar as configurações dela.",
                "forbidden", 403);
        if (company is not null && !isPlatformAdmin)
            await EnsureMerchantPermissionAsync(
                company, dto, username, ct);

        var cfg = await GetGlobalAsync(ct);
        IMerchantSettings merchant = company is null ? cfg : company;
        var templateChanged = ApplyMerchantFields(merchant, dto);
        var globalChanged = company is null
            && sent.Overlaps(MerchantFields);
        if (sent.Overlaps(PlatformFields))
        {
            ApplyPlatformFields(cfg, dto);
            globalChanged = true;
        }
        if (company is not null)
            ApplyCompanyFields(company, dto);

        if (company is not null
            && sent.Overlaps(MerchantFields.Concat(CompanyFields)
                .Concat(AdminCompanyFields)))
        {
            company.UpdatedAt = DateTime.UtcNow;
            await companies.UpdateSettingsAsync(company, ct);
            await cache.InvalidateAsync(CacheService.CompaniesKey, ct);
            await cache.InvalidateAsync(
                CacheService.BannerKey(company.Id), ct);
            if (templateChanged)
                await cache.InvalidateAsync(
                    CacheService.RepublishCountKey(company.Id), ct);
        }
        if (globalChanged)
        {
            cfg.UpdatedAt = DateTime.UtcNow;
            await settings.UpdateAsync(cfg, ct);
            await cache.InvalidateAsync(CacheService.SettingsKey, ct);
        }
        return new UpdateSettingsResponseDto(
            true, templateChanged, merchant.TemplateVersion);
    }

    private async Task<SettingsDto> GetGlobalAsync(CancellationToken ct) =>
        await cache.GetOrCreateAsync(CacheService.SettingsKey, async () =>
        {
            var current = await settings.GetAsync(ct);
            if (current is null)
            {
                await settings.EnsureAsync(ct);
                current = await settings.GetAsync(ct)
                    ?? new SettingsDto { Id = SeedIds.SettingsId };
            }
            return current;
        }, TimeSpan.FromMinutes(10), ct);

    private async Task<CompanyDto?> LoadCompanyAsync(
        UpdateSettingsDto dto, HashSet<string> sent, CancellationToken ct)
    {
        if (!sent.Contains("store_id") || dto.CompanyId == Guid.Empty)
            return null;
        return await companies.GetAsync(dto.CompanyId, ct)
            ?? throw new AppException(
                "Loja não encontrada.", "not_found", 404);
    }

    private async Task EnsureMerchantPermissionAsync(
        CompanyDto company, UpdateSettingsDto dto, string username,
        CancellationToken ct)
    {
        var sent = dto.SentFields;
        var isManager = !company.SuperUserDisabled
            && company.SuperUserUsername == username;
        if (sent.Overlaps(ManagerFields) && !isManager)
            throw new AppException(
                "Estas configurações da loja só podem ser alteradas " +
                "pelo super usuário da conta.",
                "forbidden", 403);
        var needsPermission = sent.Contains("ad_template_enabled")
            || sent.Contains("ad_template_html")
            || sent.Contains("sales_fee_percent")
            || sent.Contains("photo_limit_per_ad")
            || sent.Contains("ai_confidence_threshold");
        if (!needsPermission) return;
        var caller = await permissions.GetPermissionAsync(
            company.Id, username, ct);
        if ((sent.Contains("ad_template_enabled")
                || sent.Contains("ad_template_html"))
            && caller is not { CanEditIdentity: true })
            throw new AppException(
                "Sem liberação para alterar a identidade visual " +
                "dos anúncios.",
                "forbidden", 403);
        if (sent.Contains("sales_fee_percent")
            && caller is not { CanEditMargin: true })
            throw new AppException(
                "Sem liberação para alterar a porcentagem da venda.",
                "forbidden", 403);
        if (sent.Contains("photo_limit_per_ad")
            && caller is not { CanEditPhotoLimit: true })
            throw new AppException(
                "Sem liberação para alterar o limite de fotos.",
                "forbidden", 403);
        if (sent.Contains("ai_confidence_threshold")
            && caller is not { CanEditAiIndex: true })
            throw new AppException(
                "Sem liberação para alterar o acerto mínimo da IA.",
                "forbidden", 403);
    }

    private static bool ApplyMerchantFields(
        IMerchantSettings merchant, UpdateSettingsDto dto)
    {
        var sent = dto.SentFields;
        if (sent.Contains("cadastro_start_field"))
            merchant.InitialRegistrationField = dto.RegistrationStartField;
        if (sent.Contains("appearance"))
            merchant.Appearance = dto.Appearance;
        if (sent.Contains("page_size") && dto.PageSize is 10 or 20 or 50)
            merchant.ItemsPerPage = dto.PageSize.Value;
        if (sent.Contains("price_page_size")
            && dto.PricePageSize is 5 or 10 or 15)
            merchant.ItemsPerPagePrices = dto.PricePageSize.Value;
        if (sent.Contains("report_page_size")
            && dto.ReportPageSize is 10 or 20 or 50)
            merchant.ItemsPerPageReports = dto.ReportPageSize.Value;
        if (sent.Contains("republish_page_size")
            && dto.RepublishPageSize is 10 or 20 or 50)
            merchant.ItemsPerPageRepublish = dto.RepublishPageSize.Value;
        if (sent.Contains("catalog_page_size")
            && dto.CatalogPageSize is 5 or 10 or 15)
            merchant.ItemsPerPageCatalog = dto.CatalogPageSize.Value;
        if (sent.Contains("sales_fee_percent")
            && dto.SalesFeePercent is not null)
            merchant.SaleFeePercent = dto.SalesFeePercent.Value;

        var templateChanged = false;
        if (sent.Contains("ad_template_enabled")
            && dto.AdTemplateEnabled is not null
            && dto.AdTemplateEnabled.Value != merchant.TemplateActive)
        {
            merchant.TemplateActive = dto.AdTemplateEnabled.Value;
            templateChanged = true;
        }
        if (sent.Contains("ad_template_html")
            && dto.AdTemplateHtml != merchant.TemplateHtml)
        {
            merchant.TemplateHtml = dto.AdTemplateHtml;
            templateChanged = true;
        }
        if (templateChanged) merchant.TemplateVersion++;
        return templateChanged;
    }

    private static void ApplyPlatformFields(
        SettingsDto cfg, UpdateSettingsDto dto)
    {
        var sent = dto.SentFields;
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
    }

    private static void ApplyCompanyFields(
        CompanyDto company, UpdateSettingsDto dto)
    {
        var sent = dto.SentFields;
        if (sent.Contains("photo_limit_max") && dto.PhotoLimitMax is not null)
            company.MaxPhotosLimit = dto.PhotoLimitMax.Value;
        if (sent.Contains("photo_limit_per_ad")
            && dto.PhotoLimitPerAd is not null)
            company.PhotosPerAdLimit = Math.Min(
                dto.PhotoLimitPerAd.Value, company.MaxPhotosLimit);
        if (sent.Contains("ai_confidence_threshold")
            && dto.AiConfidenceThreshold is not null)
            company.AiConfidenceIndex = dto.AiConfidenceThreshold.Value;
        if (sent.Contains("ml_requests_per_second_override"))
            company.MlRequestsPerSecondOverride =
                dto.MlRequestsPerSecondOverride is { } companyRps
                    ? Math.Clamp(companyRps, 0.1, 20.0) : null;
        if (sent.Contains("ml_max_concurrent_override"))
            company.MlMaxConcurrentOverride =
                dto.MlMaxConcurrentOverride is { } companyConcurrent
                    ? Math.Clamp(companyConcurrent, 1, 16) : null;
    }
}
