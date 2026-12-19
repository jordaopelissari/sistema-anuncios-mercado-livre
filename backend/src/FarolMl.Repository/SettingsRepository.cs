using AutoMapper;
using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

using FarolMl.Repository.Base;

using FarolMl.Repository.Entities;

namespace FarolMl.Repository;

public sealed class SettingsRepository(IDbConnectionFactory factory, IMapper mapper)
    : RepositoryBase(factory, mapper), ISettingsRepository
{
    public Task<SettingsDto?> GetAsync(CancellationToken ct = default) =>
        QueryDtoAsync<Settings, SettingsDto>(
            "SELECT * FROM sp_settings_get()", null, ct);

    public Task EnsureAsync(CancellationToken ct = default) =>
        ExecuteProcedureAsync("CALL sp_settings_ensure()", null, ct);

    public Task UpdateAsync(SettingsDto settings, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_settings_update(@p_initial_field, @p_appearance, @p_template_active, @p_template_html, @p_template_version, @p_sale_fee_percent, @p_items_per_page, @p_items_per_page_prices, @p_items_per_page_reports, @p_items_per_page_republish, @p_items_per_page_catalog, @p_updated_at, @p_ml_requests_per_second_per_company, @p_ml_max_concurrent_per_company, @p_ml_max_concurrent_requests)",
            new
            {
                p_initial_field = settings.InitialRegistrationField,
                p_appearance = settings.Appearance,
                p_template_active = settings.TemplateActive,
                p_template_html = settings.TemplateHtml,
                p_template_version = settings.TemplateVersion,
                p_sale_fee_percent = settings.SaleFeePercent,
                p_items_per_page = settings.ItemsPerPage,
                p_items_per_page_prices = settings.ItemsPerPagePrices,
                p_items_per_page_reports = settings.ItemsPerPageReports,
                p_items_per_page_republish = settings.ItemsPerPageRepublish,
                p_items_per_page_catalog = settings.ItemsPerPageCatalog,
                p_updated_at = settings.UpdatedAt,
                p_ml_requests_per_second_per_company =
                    settings.MlRequestsPerSecondPerCompany,
                p_ml_max_concurrent_per_company =
                    settings.MlMaxConcurrentPerCompany,
                p_ml_max_concurrent_requests =
                    settings.MlMaxConcurrentRequests,
            }, ct);
}
