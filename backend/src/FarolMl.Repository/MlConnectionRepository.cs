using AutoMapper;
using Dapper;
using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

using FarolMl.Repository.Base;

using FarolMl.Repository.Entities;

namespace FarolMl.Repository;

public sealed class MlConnectionRepository(IDbConnectionFactory factory, IMapper mapper)
    : RepositoryBase(factory, mapper), IMlConnectionRepository
{
    public Task<MlConnectionDto?> GetConnectionAsync(
        Guid companyId, CancellationToken ct = default) =>
        QueryDtoAsync<MlConnection, MlConnectionDto>(
            "SELECT * FROM sp_ml_connection_get(@p_company)",
            new { p_company = companyId }, ct);

    public Task<MlConnectionDto?> GetConnectionByMlUserAsync(
        long mlUserId, CancellationToken ct = default) =>
        QueryDtoAsync<MlConnection, MlConnectionDto>(
            "SELECT * FROM sp_ml_connection_get_by_ml_user(@p_ml_user_id)",
            new { p_ml_user_id = mlUserId }, ct);

    public async Task<IReadOnlyList<MlConnectionDto>> ListConnectedAsync(
        CancellationToken ct = default)
    {
        var rows = await QueryDtosAsync<MlConnection, MlConnectionDto>(
            "SELECT * FROM sp_ml_connections_list_connected()", null, ct);
        return rows.ToList();
    }

    public Task UpsertConnectionAsync(
        MlConnectionDto connection, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_ml_connection_upsert(@p_company, @p_ml_user_id, @p_nickname, @p_scopes, @p_refresh_token_encrypted, @p_connected_by, @p_now)",
            new
            {
                p_company = connection.CompanyId,
                p_ml_user_id = connection.MlUserId,
                p_nickname = connection.Nickname,
                p_scopes = connection.Scopes,
                p_refresh_token_encrypted = connection.RefreshTokenEncrypted,
                p_connected_by = connection.ConnectedBy,
                p_now = connection.ConnectedAt,
            }, ct);

    public Task UpdateRefreshTokenAsync(
        Guid companyId, string refreshTokenEncrypted, DateTime now,
        CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_ml_connection_update_refresh(@p_company, @p_refresh_token_encrypted, @p_now)",
            new
            {
                p_company = companyId,
                p_refresh_token_encrypted = refreshTokenEncrypted,
                p_now = now,
            }, ct);

    public Task SetConnectionStatusAsync(
        Guid companyId, string status, string lastError, DateTime now,
        CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_ml_connection_set_status(@p_company, @p_status, @p_last_error, @p_now)",
            new
            {
                p_company = companyId,
                p_status = status,
                p_last_error = lastError,
                p_now = now,
            }, ct);

    public Task TouchSyncAsync(
        Guid companyId, DateTime now, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_ml_connection_touch_sync(@p_company, @p_now)",
            new { p_company = companyId, p_now = now }, ct);

    public Task DeleteConnectionAsync(
        Guid companyId, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_ml_connection_delete(@p_company)",
            new { p_company = companyId }, ct);

    public Task<bool> InsertWebhookEventAsync(
        MlWebhookEventDto webhookEvent, CancellationToken ct = default) =>
        QueryFunctionScalarAsync<bool>(
            "SELECT sp_ml_webhook_event_insert(@p_event_id, @p_topic, @p_resource, @p_ml_user_id, @p_payload, @p_now)",
            new
            {
                p_event_id = webhookEvent.EventId,
                p_topic = webhookEvent.Topic,
                p_resource = webhookEvent.Resource,
                p_ml_user_id = webhookEvent.MlUserId,
                p_payload = webhookEvent.Payload,
                p_now = webhookEvent.ReceivedAt,
            }, ct);

    public async Task<IReadOnlyList<MlWebhookEventDto>> ClaimWebhookEventsAsync(
        int limit, DateTime now, CancellationToken ct = default)
    {
        var rows = await QueryDtosAsync<MlWebhookEvent, MlWebhookEventDto>(
            "SELECT * FROM sp_ml_webhook_events_claim(@p_limit, @p_now)",
            new { p_limit = limit, p_now = now }, ct);
        return rows.ToList();
    }

    public Task CompleteWebhookEventAsync(
        Guid id, Guid? companyId, DateTime now,
        CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_ml_webhook_event_complete(@p_id, @p_company, @p_now)",
            new { p_id = id, p_company = companyId, p_now = now }, ct);

    public Task FailWebhookEventAsync(
        Guid id, string error, DateTime nextAttemptAt, bool dead,
        CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_ml_webhook_event_fail(@p_id, @p_error, @p_next_attempt_at, @p_dead)",
            new
            {
                p_id = id,
                p_error = error,
                p_next_attempt_at = nextAttemptAt,
                p_dead = dead,
            }, ct);

    public async Task<Guid> CreateImportJobAsync(
        Guid companyId, string kind, DateTime now,
        CancellationToken ct = default)
    {
        var p = new DynamicParameters();
        p.Add("p_id", Guid.CreateVersion7(), System.Data.DbType.Guid,
            System.Data.ParameterDirection.InputOutput);
        p.Add("p_company", companyId);
        p.Add("p_kind", kind);
        p.Add("p_now", now);
        await ExecuteProcedureAsync(
            "CALL sp_ml_import_job_create(@p_id, @p_company, @p_kind, @p_now)", p, ct);
        return p.Get<Guid>("p_id");
    }

    public Task UpdateImportJobAsync(
        MlImportJobDto job, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_ml_import_job_update(@p_id, @p_status, @p_total, @p_imported, @p_message, @p_finished_at)",
            new
            {
                p_id = job.Id,
                p_status = job.Status,
                p_total = job.TotalItems,
                p_imported = job.ImportedItems,
                p_message = job.Message,
                p_finished_at = job.FinishedAt,
            }, ct);

    public Task<MlImportJobDto?> ClaimNextImportJobAsync(
        DateTime now, CancellationToken ct = default) =>
        QueryDtoAsync<MlImportJob, MlImportJobDto>(
            "SELECT * FROM sp_ml_import_job_claim_next(@p_now)",
            new { p_now = now }, ct);

    public Task<MlImportJobDto?> GetLatestImportJobAsync(
        Guid companyId, string kind, CancellationToken ct = default) =>
        QueryDtoAsync<MlImportJob, MlImportJobDto>(
            "SELECT * FROM sp_ml_import_job_latest(@p_company, @p_kind)",
            new { p_company = companyId, p_kind = kind }, ct);

    public Task<Guid> UpsertImportedAdAsync(
        Guid companyId, MlItemSnapshot item, DateTime now,
        CancellationToken ct = default) =>
        QueryFunctionScalarAsync<Guid>(
            "SELECT sp_ml_ad_upsert(@p_company, @p_ml_id, @p_title, @p_price, @p_stock, @p_sku, @p_condition, @p_catalog_product_id, @p_catalog_listing, @p_stage, @p_published_at, @p_now)",
            new
            {
                p_company = companyId,
                p_ml_id = item.MlId,
                p_title = item.Title,
                p_price = item.Price,
                p_stock = item.Stock,
                p_sku = item.Sku,
                p_condition = item.Condition,
                p_catalog_product_id = item.CatalogProductId,
                p_catalog_listing = item.CatalogListing,
                p_stage = item.Stage,
                p_published_at = item.PublishedAt,
                p_now = now,
            }, ct);

    public Task<Guid> GetAdIdByMlIdAsync(
        Guid companyId, string mlId, CancellationToken ct = default) =>
        QueryFunctionScalarAsync<Guid>(
            "SELECT sp_ml_ad_id_by_ml_id(@p_company, @p_ml_id)",
            new { p_company = companyId, p_ml_id = mlId }, ct);
}
