namespace FarolMl.Domain.Interfaces;

public interface IMlOutboxRepository
{
    Task<bool> InsertCommandAsync(
        MlOutboxCommandDto command, CancellationToken ct = default);
    Task<IReadOnlyList<MlOutboxCommandDto>> ClaimCommandsAsync(
        int limit, DateTime now, CancellationToken ct = default);
    Task CompleteCommandAsync(
        Guid id, DateTime now, CancellationToken ct = default);
    Task<IReadOnlyList<OutboxCommandStatusDto>> ListRecentAsync(
        int limit, CancellationToken ct = default);
    Task FailCommandAsync(
        Guid id, string error, DateTime nextAttemptAt, bool dead,
        CancellationToken ct = default);
}
