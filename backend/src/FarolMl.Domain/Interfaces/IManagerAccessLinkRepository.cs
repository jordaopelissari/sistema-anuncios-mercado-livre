namespace FarolMl.Domain.Interfaces;

public interface IManagerAccessLinkRepository
{
    Task CreateAsync(
        Guid id, Guid companyId, string username, string tokenHash,
        string createdBy, DateTimeOffset createdAt,
        DateTimeOffset expiresAt, CancellationToken ct = default);
    Task<ManagerAccessSessionDto?> ConsumeAsync(
        string tokenHash, DateTimeOffset now,
        CancellationToken ct = default);
}
