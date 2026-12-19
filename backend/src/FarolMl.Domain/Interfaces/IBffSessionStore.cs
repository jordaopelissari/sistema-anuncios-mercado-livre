namespace FarolMl.Domain.Interfaces;

public interface IBffSessionStore
{
    Task<int> RevokeUserSessionsAsync(
        string username, CancellationToken ct = default);
    Task<bool> RevokeSessionByIdAsync(
        string sessionId, CancellationToken ct = default);
    Task<SessionReuseDto?> CheckReuseAsync(
        string sessionKey, CancellationToken ct = default);
}
