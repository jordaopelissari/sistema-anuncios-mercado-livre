using MpIa.Domain;

namespace MpIa.Repository;

public sealed class SettingsRepository(IDbConnectionFactory factory)
    : RepositoryBase(factory), ISettingsRepository
{
    public Task<Settings?> GetAsync(CancellationToken ct = default) =>
        QueryFunctionSingleOrDefaultAsync<Settings>(
            "SELECT * FROM sp_settings_get()", null, ct);

    public Task EnsureAsync(CancellationToken ct = default) =>
        ExecuteProcedureAsync("CALL sp_settings_ensure()", null, ct);

    public Task UpdateAsync(Settings settings, CancellationToken ct = default) =>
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

public sealed class CatalogRepository(IDbConnectionFactory factory)
    : RepositoryBase(factory), ICatalogRepository
{
    public Task<CatalogItem?> SearchAsync(string mode, string code, CancellationToken ct = default) =>
        QueryFunctionSingleOrDefaultAsync<CatalogItem>(
            "SELECT * FROM sp_catalog_search(@p_mode, @p_code)",
            new { p_mode = mode, p_code = code }, ct);
}

public sealed class FileRepository(IDbConnectionFactory factory)
    : RepositoryBase(factory), IFileRepository
{
    public Task<StoredFile?> GetAsync(string key, CancellationToken ct = default) =>
        QueryFunctionSingleOrDefaultAsync<StoredFile>(
            "SELECT * FROM sp_file_get(@p_key)", new { p_key = key }, ct);

    public Task SaveAsync(StoredFile file, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_file_save(@p_key, @p_mime, @p_base64, @p_updated_at)",
            new
            {
                p_key = file.Key, p_mime = file.MimeType, p_base64 = file.ContentBase64,
                p_updated_at = file.UpdatedAt,
            }, ct);
}

public sealed class SystemRepository(IDbConnectionFactory factory)
    : RepositoryBase(factory), ISystemRepository
{
    public async Task<SystemCounts> GetCountsAsync(CancellationToken ct = default)
    {
        var counts = await QueryFunctionSingleOrDefaultAsync<SystemCounts>(
            "SELECT * FROM sp_counts()", null, ct);
        return counts ?? new SystemCounts(0, 0, 0, 0, 0, 0, 0);
    }
}
