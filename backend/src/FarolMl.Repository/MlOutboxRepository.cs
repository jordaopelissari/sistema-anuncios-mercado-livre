using AutoMapper;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;
using FarolMl.Repository.Base;
using FarolMl.Repository.Entities;

namespace FarolMl.Repository;

public sealed class MlOutboxRepository(IDbConnectionFactory factory, IMapper mapper)
    : RepositoryBase(factory, mapper), IMlOutboxRepository
{
    public Task<bool> InsertCommandAsync(
        MlOutboxCommandDto command, CancellationToken ct = default) =>
        QueryFunctionScalarAsync<bool>(
            "SELECT sp_ml_outbox_command_insert(@p_id, @p_company, @p_aggregate_type, @p_aggregate_id, @p_command_type, @p_idempotency_key, @p_payload, @p_now)",
            new
            {
                p_id = command.Id,
                p_company = command.CompanyId,
                p_aggregate_type = command.AggregateType,
                p_aggregate_id = command.AggregateId,
                p_command_type = command.CommandType,
                p_idempotency_key = command.IdempotencyKey,
                p_payload = command.Payload,
                p_now = command.CreatedAt,
            }, ct);

    public async Task<IReadOnlyList<MlOutboxCommandDto>> ClaimCommandsAsync(
        int limit, DateTime now, CancellationToken ct = default)
    {
        var rows = await QueryDtosAsync<MlOutboxCommand, MlOutboxCommandDto>(
            "SELECT * FROM sp_ml_outbox_commands_claim(@p_limit, @p_now)",
            new { p_limit = limit, p_now = now }, ct);
        return rows.ToList();
    }

    public async Task<IReadOnlyList<OutboxCommandStatusDto>>
        ListRecentAsync(int limit, CancellationToken ct = default)
    {
        var rows = await QueryFunctionAsync<OutboxCommandStatusDto>(
            "SELECT * FROM sp_ml_outbox_commands_recent(@p_limit)",
            new { p_limit = limit }, ct);
        return rows.ToList();
    }

    public Task CompleteCommandAsync(
        Guid id, DateTime now, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_ml_outbox_command_complete(@p_id, @p_now)",
            new { p_id = id, p_now = now }, ct);

    public Task FailCommandAsync(
        Guid id, string error, DateTime nextAttemptAt, bool dead,
        CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_ml_outbox_command_fail(@p_id, @p_error, @p_next_attempt_at, @p_dead)",
            new
            {
                p_id = id,
                p_error = error,
                p_next_attempt_at = nextAttemptAt,
                p_dead = dead,
            }, ct);
}
