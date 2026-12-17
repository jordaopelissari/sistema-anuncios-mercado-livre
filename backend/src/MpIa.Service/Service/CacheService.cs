using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;

namespace MpIa.Service;

/// <summary>
/// Application cache over <see cref="IDistributedCache"/>.
///
/// Provider (Cache:Provider): "Redis" uses StackExchange.Redis (the
/// `redis` service in the compose files; see README) and "Memory" uses
/// the process's in-memory cache. Redis is what allows running the API
/// on several replicas (future Kubernetes): the cache stops being local
/// and becomes shared. Without Redis configured, it falls back to memory
/// with a warning in the log — nothing breaks, there is just no sharing
/// between replicas.
///
/// What is cached (with invalidation on write):
/// - global settings ("settings:global")
/// - company list ("companies:all") and banner per company ("banner:{company}")
/// - republish-queue count ("republish:count:{company}", short TTL)
/// Ad lists are NOT cached: they change on every write and pagination is
/// already server-side.
/// </summary>
public sealed class CacheService(IDistributedCache cache, IConfiguration config)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public bool IsRedisActive =>
        string.Equals(config["Cache:Provider"], "Redis", StringComparison.OrdinalIgnoreCase);

    public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
    {
        var bytes = await cache.GetAsync(key, ct);
        if (bytes is null) return default;
        return JsonSerializer.Deserialize<T>(bytes, Json);
    }

    public async Task SetAsync<T>(string key, T value,
        TimeSpan? absoluteExpiration = null, CancellationToken ct = default)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(value, Json);
        await cache.SetAsync(key, bytes, new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = absoluteExpiration ?? TimeSpan.FromMinutes(10),
        }, ct);
    }

    public async Task<T> GetOrCreateAsync<T>(string key,
        Func<Task<T>> factory, TimeSpan? absoluteExpiration = null,
        CancellationToken ct = default)
    {
        var current = await GetAsync<T>(key, ct);
        if (current is not null) return current;
        var created = await factory();
        await SetAsync(key, created, absoluteExpiration, ct);
        return created;
    }

    public Task InvalidateAsync(string key, CancellationToken ct = default) =>
        cache.RemoveAsync(key, ct);

    public static string SettingsKey => "settings:global";
    public static string CompaniesKey => "companies:all";
    public static string BannerKey(string companyId) => $"banner:{companyId}";
    public static string RepublishCountKey(string companyId) =>
        $"republish:count:{companyId}";
}
