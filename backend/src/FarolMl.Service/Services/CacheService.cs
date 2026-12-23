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
        try
        {
            return JsonSerializer.Deserialize<T>(bytes, Json);
        }
        catch (Exception ex) when (ex is JsonException or FormatException)
        {
            await cache.RemoveAsync(key, ct);
            return default;
        }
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

    public static string SettingsKey => "settings:global:v2";
    public static string CompaniesKey => "companies:all:v2";
    public static string BannerKey(Guid companyId) => "banner:v2:" + companyId;
    public static string RepublishCountKey(Guid companyId) =>
        "republish:count:v2:" + companyId;
    public static string DispatchTodayKey(Guid companyId, string date) =>
        "dispatch:today:v1:" + companyId + ":" + date;
    public static string SalesStatusKey(
        Guid companyId, int periodDays, string date) =>
        "sales:status:v1:" + companyId + ":" + periodDays + ":" + date;
}
