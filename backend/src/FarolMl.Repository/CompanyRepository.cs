using AutoMapper;
using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

using FarolMl.Repository.Base;

using FarolMl.Repository.Entities;

namespace FarolMl.Repository;

public sealed class CompanyRepository(IDbConnectionFactory factory, IMapper mapper)
    : RepositoryBase(factory, mapper), ICompanyRepository
{
    public async Task<IReadOnlyList<CompanyDto>> ListAsync(CancellationToken ct = default)
    {
        var rows = await QueryDtosAsync<Company, CompanyDto>("SELECT * FROM sp_companies_list()", null, ct);
        return rows.ToList();
    }

    public Task<CompanyDto?> GetAsync(Guid id, CancellationToken ct = default) =>
        QueryDtoAsync<Company, CompanyDto>(
            "SELECT * FROM sp_company_get(@p_id)", new { p_id = id }, ct);

    public Task UpdateAsync(CompanyDto company, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_company_update(@p_id, @p_name, @p_tagline, @p_theme, @p_logo, @p_custom_logo_key, @p_super_user_username, @p_super_user_email, @p_super_user_disabled, @p_active, @p_inactive_reason, @p_photos_per_ad_limit, @p_max_photos_limit, @p_ai_confidence_index, @p_updated_at, @p_ml_requests_per_second_override, @p_ml_max_concurrent_override, @p_plan)",
            new
            {
                p_id = company.Id, p_slug = company.Slug, p_name = company.Name, p_tagline = company.Tagline,
                p_theme = company.Theme, p_logo = company.Logo,
                p_custom_logo_key = company.CustomLogoKey,
                p_super_user_username = company.SuperUserUsername,
                p_super_user_email = company.SuperUserEmail,
                p_super_user_disabled = company.SuperUserDisabled,
                p_active = company.Active, p_inactive_reason = company.InactiveReason,
                p_photos_per_ad_limit = company.PhotosPerAdLimit,
                p_max_photos_limit = company.MaxPhotosLimit,
                p_ai_confidence_index = company.AiConfidenceIndex,
                p_updated_at = company.UpdatedAt,
                p_ml_requests_per_second_override =
                    company.MlRequestsPerSecondOverride,
                p_ml_max_concurrent_override =
                    company.MlMaxConcurrentOverride,
                p_plan = company.Plan,
            }, ct);

    public Task UpdateSettingsAsync(CompanyDto company, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_company_settings_update(@p_id, @p_initial_field, @p_appearance, @p_template_active, @p_template_html, @p_template_version, @p_sale_fee_percent, @p_items_per_page, @p_items_per_page_prices, @p_items_per_page_reports, @p_items_per_page_republish, @p_items_per_page_catalog, @p_photos_per_ad_limit, @p_max_photos_limit, @p_ai_confidence_index, @p_ml_requests_per_second_override, @p_ml_max_concurrent_override, @p_updated_at)",
            new
            {
                p_id = company.Id,
                p_initial_field = company.InitialRegistrationField,
                p_appearance = company.Appearance,
                p_template_active = company.TemplateActive,
                p_template_html = company.TemplateHtml,
                p_template_version = company.TemplateVersion,
                p_sale_fee_percent = company.SaleFeePercent,
                p_items_per_page = company.ItemsPerPage,
                p_items_per_page_prices = company.ItemsPerPagePrices,
                p_items_per_page_reports = company.ItemsPerPageReports,
                p_items_per_page_republish = company.ItemsPerPageRepublish,
                p_items_per_page_catalog = company.ItemsPerPageCatalog,
                p_photos_per_ad_limit = company.PhotosPerAdLimit,
                p_max_photos_limit = company.MaxPhotosLimit,
                p_ai_confidence_index = company.AiConfidenceIndex,
                p_ml_requests_per_second_override =
                    company.MlRequestsPerSecondOverride,
                p_ml_max_concurrent_override =
                    company.MlMaxConcurrentOverride,
                p_updated_at = company.UpdatedAt,
            }, ct);

    public Task CreateAsync(CompanyDto company, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_company_create(@p_id, @p_slug, @p_name, @p_tagline, @p_super_user_username, @p_super_user_email, @p_plan, @p_updated_at)",
            new
            {
                p_id = company.Id, p_slug = company.Slug, p_name = company.Name,
                p_tagline = company.Tagline,
                p_super_user_username = company.SuperUserUsername,
                p_super_user_email = company.SuperUserEmail,
                p_plan = company.Plan, p_updated_at = company.UpdatedAt,
            }, ct);

    public Task SetPlanAsync(Guid companyId, string plan, DateTime now,
        CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_company_set_plan(@p_id, @p_plan, @p_updated_at)",
            new { p_id = companyId, p_plan = plan, p_updated_at = now }, ct);

    public async Task<bool> IsSignupEmailTakenAsync(string email,
        CancellationToken ct = default)
    {
        return await QueryFunctionScalarAsync<bool>(
            "SELECT sp_signup_email_taken(@p_email)",
            new { p_email = email }, ct);
    }

    public Task DeletePermissionsAsync(Guid companyId, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_company_delete_permissions(@p_company)", new { p_company = companyId }, ct);
}
