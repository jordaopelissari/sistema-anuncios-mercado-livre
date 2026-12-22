using AutoMapper;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;
using FarolMl.Repository.Base;
using FarolMl.Repository.Entities;

namespace FarolMl.Repository;

public sealed class ManagerAccessLinkRepository(
    IDbConnectionFactory factory, IMapper mapper)
    : RepositoryBase(factory, mapper), IManagerAccessLinkRepository
{
    public Task CreateAsync(
        Guid id, Guid companyId, string username, string tokenHash,
        string createdBy, DateTimeOffset createdAt,
        DateTimeOffset expiresAt, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_manager_access_link_create(@p_id, @p_company, @p_username, @p_token_hash, @p_created_by, @p_created_at, @p_expires_at)",
            new
            {
                p_id = id,
                p_company = companyId,
                p_username = username,
                p_token_hash = tokenHash,
                p_created_by = createdBy,
                p_created_at = createdAt,
                p_expires_at = expiresAt,
            }, ct);

    public Task<ManagerAccessSessionDto?> ConsumeAsync(
        string tokenHash, DateTimeOffset now,
        CancellationToken ct = default) =>
        QueryDtoAsync<ManagerAccessSession, ManagerAccessSessionDto>(
            "SELECT * FROM sp_manager_access_link_consume(@p_token_hash, @p_now)",
            new { p_token_hash = tokenHash, p_now = now }, ct);
}
