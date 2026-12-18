using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.Services;

public sealed class CacheService(IDistributedCache cache, IConfiguration config) : ICacheService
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
