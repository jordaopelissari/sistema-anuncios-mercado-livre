using System.Data;

namespace FarolMl.Domain.Interfaces;

public interface IMlConnectionRepository
{
    Task<MlConnectionDto?> GetConnectionAsync(
        string companyId, CancellationToken ct = default);
    Task<MlConnectionDto?> GetConnectionByMlUserAsync(
        long mlUserId, CancellationToken ct = default);
    Task<IReadOnlyList<MlConnectionDto>> ListConnectedAsync(
        CancellationToken ct = default);
    Task UpsertConnectionAsync(
        MlConnectionDto connection, CancellationToken ct = default);
    Task UpdateRefreshTokenAsync(
        string companyId, string refreshTokenEncrypted, DateTime now,
        CancellationToken ct = default);
    Task SetConnectionStatusAsync(
        string companyId, string status, string lastError, DateTime now,
        CancellationToken ct = default);
    Task TouchSyncAsync(
        string companyId, DateTime now, CancellationToken ct = default);
    Task DeleteConnectionAsync(
        string companyId, CancellationToken ct = default);

    Task<bool> InsertWebhookEventAsync(
        MlWebhookEventDto webhookEvent, CancellationToken ct = default);
    Task<IReadOnlyList<MlWebhookEventDto>> ClaimWebhookEventsAsync(
        int limit, DateTime now, CancellationToken ct = default);
    Task CompleteWebhookEventAsync(
        long id, string companyId, DateTime now,
        CancellationToken ct = default);
    Task FailWebhookEventAsync(
        long id, string error, DateTime nextAttemptAt, bool dead,
        CancellationToken ct = default);
    Task<int> CreateImportJobAsync(
        string companyId, DateTime now, CancellationToken ct = default);
    Task UpdateImportJobAsync(
        MlImportJobDto job, CancellationToken ct = default);
    Task<MlImportJobDto?> ClaimNextImportJobAsync(
        DateTime now, CancellationToken ct = default);
    Task<MlImportJobDto?> GetLatestImportJobAsync(
        string companyId, CancellationToken ct = default);

    Task<int> UpsertImportedAdAsync(
        string companyId, MlItemSnapshot item, DateTime now,
        CancellationToken ct = default);
    Task<int> GetAdIdByMlIdAsync(
        string companyId, string mlId, CancellationToken ct = default);
}
