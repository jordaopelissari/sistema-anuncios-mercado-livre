using System.Data;

namespace FarolMl.Domain.Interfaces;

public interface IMlConnectionRepository
{
    Task<MlConnectionDto?> GetConnectionAsync(
        Guid companyId, CancellationToken ct = default);
    Task<MlConnectionDto?> GetConnectionByMlUserAsync(
        long mlUserId, CancellationToken ct = default);
    Task<IReadOnlyList<MlConnectionDto>> ListConnectedAsync(
        CancellationToken ct = default);
    Task UpsertConnectionAsync(
        MlConnectionDto connection, CancellationToken ct = default);
    Task UpdateRefreshTokenAsync(
        Guid companyId, string refreshTokenEncrypted, DateTime now,
        CancellationToken ct = default);
    Task SetConnectionStatusAsync(
        Guid companyId, string status, string lastError, DateTime now,
        CancellationToken ct = default);
    Task TouchSyncAsync(
        Guid companyId, DateTime now, CancellationToken ct = default);
    Task DeleteConnectionAsync(
        Guid companyId, CancellationToken ct = default);

    Task<bool> InsertWebhookEventAsync(
        MlWebhookEventDto webhookEvent, CancellationToken ct = default);
    Task<IReadOnlyList<MlWebhookEventDto>> ClaimWebhookEventsAsync(
        int limit, DateTime now, CancellationToken ct = default);
    Task CompleteWebhookEventAsync(
        Guid id, Guid? companyId, DateTime now,
        CancellationToken ct = default);
    Task FailWebhookEventAsync(
        Guid id, string error, DateTime nextAttemptAt, bool dead,
        CancellationToken ct = default);
    Task<Guid> CreateImportJobAsync(
        Guid companyId, string kind, DateTime now,
        CancellationToken ct = default);
    Task UpdateImportJobAsync(
        MlImportJobDto job, CancellationToken ct = default);
    Task<MlImportJobDto?> ClaimNextImportJobAsync(
        DateTime now, CancellationToken ct = default);
    Task<MlImportJobDto?> GetLatestImportJobAsync(
        Guid companyId, string kind, CancellationToken ct = default);

    Task<Guid> UpsertImportedAdAsync(
        Guid companyId, MlItemSnapshot item, DateTime now,
        CancellationToken ct = default);
    Task<Guid> GetAdIdByMlIdAsync(
        Guid companyId, string mlId, CancellationToken ct = default);
}
