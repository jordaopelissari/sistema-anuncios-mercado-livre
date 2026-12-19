using System.Collections.Concurrent;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using FarolMl.Domain;
using StackExchange.Redis;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.ExternalServices.MercadoLivre;

public sealed class RedisMercadoLivreRateLimiter(
    IConfiguration config,
    MercadoLivreRateLimitOptionsProvider options,
    InMemoryMercadoLivreRateLimiter fallback,
    ILogger<RedisMercadoLivreRateLimiter> log)
    : IMercadoLivreRateLimiter
{
    private const string ReserveSlotScript = """
        local now = tonumber(ARGV[1])
        local interval = tonumber(ARGV[2])
        local next = tonumber(redis.call('GET', KEYS[1]) or '0')
        local slot = math.max(now, next)
        redis.call('SET', KEYS[1], slot + interval, 'PX', interval * 4 + 60000)
        return slot - now
        """;

    private readonly Lazy<ConnectionMultiplexer?> _redis = new(() =>
    {
        try
        {
            var configuration = ConfigurationOptions.Parse(
                config["Cache:Redis"] ?? "localhost:6379");
            configuration.AbortOnConnectFail = false;
            configuration.ConnectTimeout = 2000;
            configuration.SyncTimeout = 2000;
            return ConnectionMultiplexer.Connect(configuration);
        }
        catch (Exception ex)
        {
            log.LogWarning(ex,
                "Rate limit: Redis unavailable; using in-memory limiter.");
            return null;
        }
    });
    private DateTimeOffset _redisDownUntil = DateTimeOffset.MinValue;

    public async Task<T> ExecuteAsync<T>(
        string companyId,
        Func<CancellationToken, Task<T>> operation,
        CancellationToken ct = default)
    {
        var redis = _redis.Value;
        if (redis is null || !redis.IsConnected
            || DateTimeOffset.UtcNow < _redisDownUntil)
            return await fallback.ExecuteAsync(companyId, operation, ct);

        var limits = await options.GetAsync(ct);
        var (rps, maxConcurrent) = limits.ForCompany(companyId);
        var key = string.IsNullOrWhiteSpace(companyId)
            ? "(sem-loja)" : companyId;
        var deadline = DateTimeOffset.UtcNow + limits.MaxQueueWait;
        var db = redis.GetDatabase();
        var companyKey = $"ml:rl:inflight:company:{key}";
        var globalKey = "ml:rl:inflight:global";
        var acquiredCompany = false;
        var acquiredGlobal = false;
        try
        {
            var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var intervalMs = (long)(1000.0 / rps);
            var waitMs = (long)await db.ScriptEvaluateAsync(
                ReserveSlotScript,
                [$"ml:rl:next:{key}"],
                [nowMs, intervalMs]);
            if (waitMs > 0)
            {
                if (DateTimeOffset.UtcNow
                    + TimeSpan.FromMilliseconds(waitMs) > deadline)
                    throw RateLimitQueue.Full(log, companyId);
                await Task.Delay(TimeSpan.FromMilliseconds(waitMs), ct);
            }

            acquiredCompany = await AcquireAsync(
                db, companyKey, maxConcurrent, deadline, ct);
            if (!acquiredCompany)
                throw RateLimitQueue.Full(log, companyId);
            acquiredGlobal = await AcquireAsync(
                db, globalKey, limits.MaxConcurrentRequests, deadline, ct);
            if (!acquiredGlobal)
                throw RateLimitQueue.Full(log, companyId);
            return await operation(ct);
        }
        catch (RedisException ex)
        {
            _redisDownUntil = DateTimeOffset.UtcNow.AddSeconds(30);
            log.LogWarning(ex,
                "Rate limit: Redis failed mid-call; falling back to " +
                "in-memory limiter for 30s.");
            if (!acquiredCompany && !acquiredGlobal)
                return await fallback.ExecuteAsync(companyId, operation, ct);
            throw;
        }
        finally
        {
            try
            {
                if (acquiredGlobal)
                    await db.StringDecrementAsync(globalKey);
                if (acquiredCompany)
                    await db.StringDecrementAsync(companyKey);
            }
            catch (RedisException)
            {

            }
        }
    }

    private static async Task<bool> AcquireAsync(
        IDatabase db, string key, int limit,
        DateTimeOffset deadline, CancellationToken ct)
    {
        while (true)
        {
            var inFlight = await db.StringIncrementAsync(key);
            await db.KeyExpireAsync(key, TimeSpan.FromSeconds(60));
            if (inFlight <= limit) return true;
            await db.StringDecrementAsync(key);
            if (DateTimeOffset.UtcNow.AddMilliseconds(100) > deadline)
                return false;
            await Task.Delay(100, ct);
        }
    }

    public Task ExecuteAsync(
        string companyId,
        Func<CancellationToken, Task> operation,
        CancellationToken ct = default) =>
        ExecuteAsync<object?>(
            companyId,
            async token =>
            {
                await operation(token);
                return null;
            },
            ct);
}
