using AutoMapper;
using Dapper;
using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

using FarolMl.Repository.Base;

using FarolMl.Repository.Entities;

namespace FarolMl.Repository;

public sealed class AdRepository(IDbConnectionFactory factory, IMapper mapper)
    : RepositoryBase(factory, mapper), IAdRepository
{
    public Task<AdDto?> GetAsync(Guid id, CancellationToken ct = default) =>
        QueryDtoAsync<Ad, AdDto>(
            "SELECT * FROM sp_ad_get(@id)", new { id }, ct);

    public async Task<(IReadOnlyList<AdDto> Ads, AdCounts Counts)> ListAsync(
        Guid companyId, string stage, string search, string sort,
        int offset, int? limit, CancellationToken ct = default)
    {
        var ads = await QueryDtosAsync<Ad, AdDto>(
            "SELECT * FROM sp_ads_list(@company, @stage, @search, @sort, @offset, @limit)",
            new { company = companyId, stage, search, sort, offset, limit }, ct);
        var counts = await QueryFunctionSingleOrDefaultAsync<AdCounts>(
            "SELECT * FROM sp_ads_counts(@company, @stage, @search)",
            new { company = companyId, stage, search }, ct);
        return (ads, counts
            ?? new AdCounts(0, 0, 0, 0, 0, 0, 0, 0));
    }

    public async Task<(IReadOnlyList<AdDto> Ads, long Total)> GetReportAsync(
        Guid companyId, string report, string sort,
        int offset, int limit, CancellationToken ct = default)
    {
        var ads = await QueryDtosAsync<Ad, AdDto>(
            "SELECT * FROM sp_ads_report(@company, @report, @sort, @offset, @limit)",
            new { company = companyId, report, sort, offset, limit }, ct);
        var total = await QueryFunctionScalarAsync<long>(
            "SELECT sp_ads_report_total(@company, @report)",
            new { company = companyId, report }, ct);
        return (ads, total);
    }

    public async Task<(IReadOnlyList<AdDto> Ads, long Total)> GetRepublishQueueAsync(
        Guid companyId, string sort, int offset, int limit,
        CancellationToken ct = default)
    {
        var ads = await QueryDtosAsync<Ad, AdDto>(
            "SELECT * FROM sp_ads_republish_queue(@company, @sort, @offset, @limit)",
            new { company = companyId, sort, offset, limit }, ct);
        var total = await QueryFunctionScalarAsync<long>(
            "SELECT sp_ads_republish_queue_total(@company)",
            new { company = companyId }, ct);
        return (ads, total);
    }

    public Task<long> CountRepublishAsync(Guid companyId, CancellationToken ct = default) =>
        QueryFunctionScalarAsync<long>(
            "SELECT sp_ads_count_republish(@company)",
            new { company = companyId }, ct);

    public async Task<IReadOnlyList<RepublishItem>> RepublishBatchAsync(
        Guid companyId, IReadOnlyList<Guid> ids, int version, bool active,
        DateTime now, CancellationToken ct = default)
    {
        var rows = await QueryFunctionAsync<RepublishItem>(
            "SELECT * FROM sp_ads_republish_batch(@company, @ids, @version, @active, @now)",
            new { company = companyId, ids = ids.ToArray(), version, active, now }, ct);
        return rows.ToList();
    }

    public async Task<IReadOnlyList<PriceAnalysisRow>> GetPriceAnalysisAsync(
        Guid companyId, CancellationToken ct = default)
    {
        var rows = await QueryFunctionAsync<PriceAnalysisRow>(
            "SELECT * FROM sp_prices_analysis(@company)", new { company = companyId }, ct);
        return rows.ToList();
    }

    public async Task<Guid> CreateAsync(AdDto ad, CancellationToken ct = default)
    {
        var p = new DynamicParameters();
        p.Add("p_id", Guid.CreateVersion7(), System.Data.DbType.Guid,
            System.Data.ParameterDirection.InputOutput);
        p.Add("p_company", ad.CompanyId);
        p.Add("p_title", ad.Title);
        p.Add("p_photo_key", ad.PhotoKey);
        p.Add("p_price", ad.Price);
        p.Add("p_stock", ad.Stock);
        p.Add("p_sku", ad.Sku);
        p.Add("p_barcode", ad.Barcode);
        p.Add("p_part_number", ad.PartNumber);
        p.Add("p_oem_code", ad.OemCode);
        p.Add("p_ml_id", ad.MlId);
        p.Add("p_stage", ad.Stage);
        p.Add("p_notes", ad.Notes);
        p.Add("p_created_at", ad.CreatedAt);
        p.Add("p_updated_at", ad.UpdatedAt);
        p.Add("p_condition", ad.Condition);
        p.Add("p_catalog_product_id", ad.CatalogProductId);
        p.Add("p_catalog_listing", ad.CatalogListing);
        await ExecuteProcedureAsync(
            "CALL sp_ad_create(@p_id, @p_company, @p_title, @p_photo_key, @p_price, @p_stock, @p_sku, @p_barcode, @p_part_number, @p_oem_code, @p_ml_id, @p_stage, @p_notes, @p_created_at, @p_updated_at, @p_condition, @p_catalog_product_id, @p_catalog_listing)",
            p, ct);
        return p.Get<Guid>("p_id");
    }

    public Task UpdateAsync(AdDto ad, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_ad_update(@p_id, @p_company, @p_title, @p_photo_key, @p_price, @p_stock, @p_sku, @p_barcode, @p_part_number, @p_oem_code, @p_ml_id, @p_stage, @p_notes, @p_template_version, @p_template_active, @p_template_republished_at, @p_market_price, @p_ml_sync_status, @p_ml_sync_message, @p_updated_at, @p_condition, @p_catalog_product_id, @p_catalog_listing, @p_published_at)",
            new
            {
                p_id = ad.Id, p_company = ad.CompanyId, p_title = ad.Title,
                p_photo_key = ad.PhotoKey, p_price = ad.Price, p_stock = ad.Stock,
                p_sku = ad.Sku, p_barcode = ad.Barcode,
                p_part_number = ad.PartNumber, p_oem_code = ad.OemCode,
                p_ml_id = ad.MlId, p_stage = ad.Stage,
                p_notes = ad.Notes,
                p_template_version = ad.TemplateVersion,
                p_template_active = ad.TemplateActive,
                p_template_republished_at = ad.TemplateRepublishedAt,
                p_market_price = ad.MarketPrice,
                p_ml_sync_status = ad.MlSyncStatus,
                p_ml_sync_message = ad.MlSyncMessage,
                p_updated_at = ad.UpdatedAt,
                p_condition = ad.Condition,
                p_catalog_product_id = ad.CatalogProductId,
                p_catalog_listing = ad.CatalogListing,
                p_published_at = ad.PublishedAt,
            }, ct);

    public Task DeleteAsync(Guid id, Guid companyId, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_ad_delete(@p_id, @p_company)",
            new { p_id = id, p_company = companyId }, ct);

    public Task SetMarketPriceAsync(Guid id, decimal marketPrice, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_ad_set_market_price(@p_id, @p_market_price)",
            new { p_id = id, p_market_price = marketPrice }, ct);

    public Task SetPriceAsync(Guid id, Guid companyId, decimal price, string mlSyncStatus,
        string mlSyncMessage, DateTime now, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_ad_set_price(@p_id, @p_company, @p_price, @p_ml_sync_status, @p_ml_sync_message, @p_updated_at)",
            new
            {
                p_id = id, p_company = companyId, p_price = price,
                p_ml_sync_status = mlSyncStatus,
                p_ml_sync_message = mlSyncMessage,
                p_updated_at = now,
            }, ct);
}
