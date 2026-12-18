namespace FarolMl.Domain.Interfaces;

public interface ICacheService
{
    bool IsRedisActive { get; }
    Task<T?> GetAsync<T>(string key, CancellationToken ct = default);
    Task SetAsync<T>(string key, T value,
        TimeSpan? absoluteExpiration = null, CancellationToken ct = default);
    Task<T> GetOrCreateAsync<T>(string key, Func<Task<T>> factory,
        TimeSpan? absoluteExpiration = null, CancellationToken ct = default);
    Task InvalidateAsync(string key, CancellationToken ct = default);
}
