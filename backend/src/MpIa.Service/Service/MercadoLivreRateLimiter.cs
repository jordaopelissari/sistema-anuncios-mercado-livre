using System.Collections.Concurrent;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MpIa.Domain;
using StackExchange.Redis;

namespace MpIa.Service;

// ─────────────────────────────────────────────────────────────────────────────
// Rate limiting for every Mercado Livre API access, so the application
// never floods the API and gets blocked. The real limit is per Client ID
// (shared by every company using FarolML), and the control Jordao asked
// for is PER COMPANY: one store must not flood nor hurt the others.
//
// Three ceilings apply at once:
// - Per company: at most N requests START per second (default 2),
//   spaced out — no simultaneous burst from one store. If the store
//   already used its limit inside that second, the next request WAITS
//   in an ordered queue: the screen just gets slower, no error. Only a
//   queue wait beyond the configured ceiling is refused, with a clear
//   message.
// - Per company: at most N calls in flight at the same time (default 2).
// - Global: at most N calls in flight across all companies (default 4),
//   protecting the shared Client ID quota.
//
// Values come from the database (platform admin edits them in the UI:
// default per company + optional override per company), cached for a
// few seconds; without a saved value the appsettings defaults apply:
// MercadoLivre:MaxRequestsPerSecondPerCompany,
// MercadoLivre:MaxConcurrentRequestsPerCompany,
// MercadoLivre:MaxConcurrentRequests, MercadoLivre:MaxQueueWaitSeconds.
//
// State: in memory by default (single API instance today, no new
// dependency). When the cache is configured as Redis
// (Cache:Provider = "Redis"), the pacing state lives in Redis so
// several API instances share one limit; if Redis is unavailable the
// limiter falls back to memory instead of breaking.
//
// The limiter wraps BOTH implementations (local/mock and real API)
// behind the same interface, so the simulation paces exactly like
// production will, and no code path (sync job, catalog search,
// question answer) reaches the API outside it.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>Effective limits for one moment in time.</summary>
public sealed record MercadoLivreRateLimitOptions(
    double RequestsPerSecondPerCompany,
    int MaxConcurrentPerCompany,
    int MaxConcurrentRequests,
    TimeSpan MaxQueueWait,
    IReadOnlyDictionary<string, (double? Rps, int? Concurrent)> Overrides)
{
    public (double Rps, int Concurrent) ForCompany(string companyId)
    {
        if (Overrides.TryGetValue(companyId, out var o))
            return (o.Rps ?? RequestsPerSecondPerCompany,
                    o.Concurrent ?? MaxConcurrentPerCompany);
        return (RequestsPerSecondPerCompany, MaxConcurrentPerCompany);
    }
}

/// <summary>Reads the admin-saved limits from the database with a short
/// cache, falling back to the appsettings defaults.</summary>
public sealed class MercadoLivreRateLimitOptionsProvider(
    IConfiguration config,
    IServiceScopeFactory scopeFactory,
    ILogger<MercadoLivreRateLimitOptionsProvider> log)
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30);
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private MercadoLivreRateLimitOptions? _cached;
    private DateTimeOffset _cachedAt = DateTimeOffset.MinValue;

    private MercadoLivreRateLimitOptions FromAppSettings(
        IReadOnlyDictionary<string, (double?, int?)>? overrides = null) =>
        new(
            Math.Clamp(config.GetValue(
                "MercadoLivre:MaxRequestsPerSecondPerCompany", 2.0), 0.1, 20.0),
            Math.Clamp(config.GetValue(
                "MercadoLivre:MaxConcurrentRequestsPerCompany", 2), 1, 16),
            Math.Clamp(config.GetValue(
                "MercadoLivre:MaxConcurrentRequests", 4), 1, 32),
            TimeSpan.FromSeconds(Math.Clamp(config.GetValue(
                "MercadoLivre:MaxQueueWaitSeconds", 10.0), 1.0, 120.0)),
            overrides ?? new Dictionary<string, (double?, int?)>());

    public async Task<MercadoLivreRateLimitOptions> GetAsync(
        CancellationToken ct = default)
    {
        if (_cached is not null
            && DateTimeOffset.UtcNow - _cachedAt < CacheTtl)
            return _cached;
        if (!await _refreshGate.WaitAsync(0, ct))
            return _cached ?? FromAppSettings();
        try
        {
            if (_cached is not null
                && DateTimeOffset.UtcNow - _cachedAt < CacheTtl)
                return _cached;
            using var scope = scopeFactory.CreateScope();
            var settingsRepo = scope.ServiceProvider
                .GetRequiredService<ISettingsRepository>();
            var companiesRepo = scope.ServiceProvider
                .GetRequiredService<ICompanyRepository>();
            var settings = await settingsRepo.GetAsync(ct);
            var companies = await companiesRepo.ListAsync(ct);
            var defaults = FromAppSettings();
            var overrides = companies
                .Where(c => c.MlRequestsPerSecondOverride is not null
                    || c.MlMaxConcurrentOverride is not null)
                .ToDictionary(
                    c => c.Id,
                    c => (c.MlRequestsPerSecondOverride,
                          c.MlMaxConcurrentOverride));
            _cached = defaults with
            {
                RequestsPerSecondPerCompany =
                    settings?.MlRequestsPerSecondPerCompany
                        ?? defaults.RequestsPerSecondPerCompany,
                MaxConcurrentPerCompany =
                    settings?.MlMaxConcurrentPerCompany
                        ?? defaults.MaxConcurrentPerCompany,
                MaxConcurrentRequests =
                    settings?.MlMaxConcurrentRequests
                        ?? defaults.MaxConcurrentRequests,
                Overrides = overrides,
            };
            _cachedAt = DateTimeOffset.UtcNow;
            return _cached;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Database not ready (bootstrap) or transient failure: the
            // appsettings defaults keep the limiter working.
            log.LogWarning(ex,
                "Rate limit: could not read saved limits; using defaults.");
            return _cached ?? FromAppSettings();
        }
        finally
        {
            _refreshGate.Release();
        }
    }
}

/// <summary>The pacing gate every integration call passes through.</summary>
public interface IMercadoLivreRateLimiter
{
    Task<T> ExecuteAsync<T>(
        string companyId,
        Func<CancellationToken, Task<T>> operation,
        CancellationToken ct = default);

    Task ExecuteAsync(
        string companyId,
        Func<CancellationToken, Task> operation,
        CancellationToken ct = default);
}

/// <summary>Shared queue-full refusal (clear PT message for the UI).</summary>
internal static class RateLimitQueue
{
    public static AppException Full(ILogger log, string companyId)
    {
        log.LogWarning(
            "Mercado Livre rate limiter: queue wait limit reached for " +
            "company {CompanyId}; request refused instead of flooding.",
            companyId);
        return new AppException(
            "Muitas consultas simultâneas ao Mercado Livre neste " +
            "momento. Aguarde alguns segundos e tente de novo.");
    }
}

/// <summary>Async semaphore whose limit can change at runtime (the
/// admin edits limits without restarting the API).</summary>
internal sealed class AdjustableSemaphore
{
    private readonly object _lock = new();
    private readonly Queue<TaskCompletionSource> _waiters = new();
    private int _inFlight;

    public async Task<bool> WaitAsync(
        int limit, TimeSpan timeout, CancellationToken ct)
    {
        TaskCompletionSource waiter;
        lock (_lock)
        {
            if (_inFlight < limit && _waiters.Count == 0)
            {
                _inFlight++;
                return true;
            }
            waiter = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously);
            _waiters.Enqueue(waiter);
        }
        using var timeoutCts = CancellationTokenSource
            .CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(timeout);
        try
        {
            await waiter.Task.WaitAsync(timeoutCts.Token);
            return true;
        }
        catch (OperationCanceledException)
        {
            lock (_lock)
            {
                // If we were granted while timing out, hand the slot on.
                if (waiter.Task.IsCompletedSuccessfully)
                {
                    _inFlight--;
                    GrantNext(limit);
                }
                else
                {
                    waiter.TrySetCanceled();
                }
            }
            if (ct.IsCancellationRequested) throw;
            return false;
        }
    }

    public void Release(int limit)
    {
        lock (_lock)
        {
            _inFlight = Math.Max(0, _inFlight - 1);
            GrantNext(limit);
        }
    }

    private void GrantNext(int limit)
    {
        while (_inFlight < limit && _waiters.Count > 0)
        {
            var next = _waiters.Dequeue();
            if (next.TrySetResult())
                _inFlight++;
        }
    }
}

/// <summary>In-memory limiter: the default for a single API instance.</summary>
public sealed class InMemoryMercadoLivreRateLimiter(
    MercadoLivreRateLimitOptionsProvider options,
    ILogger<InMemoryMercadoLivreRateLimiter> log)
    : IMercadoLivreRateLimiter
{
    private sealed class CompanyGate
    {
        public readonly SemaphoreSlim Reservation = new(1, 1);
        public readonly AdjustableSemaphore Concurrent = new();
        public DateTimeOffset NextSlot = DateTimeOffset.MinValue;
    }

    private readonly ConcurrentDictionary<string, CompanyGate> _companies =
        new(StringComparer.Ordinal);
    private readonly AdjustableSemaphore _global = new();

    public async Task<T> ExecuteAsync<T>(
        string companyId,
        Func<CancellationToken, Task<T>> operation,
        CancellationToken ct = default)
    {
        var limits = await options.GetAsync(ct);
        var (rps, maxConcurrent) = limits.ForCompany(companyId);
        var gate = _companies.GetOrAdd(
            string.IsNullOrWhiteSpace(companyId) ? "(sem-loja)" : companyId,
            _ => new CompanyGate());
        var deadline = DateTimeOffset.UtcNow + limits.MaxQueueWait;

        // Reserve this company's next start slot, in arrival order.
        // Above the per-second rate the request simply waits its turn.
        var interval = TimeSpan.FromSeconds(1.0 / rps);
        DateTimeOffset slot;
        await gate.Reservation.WaitAsync(ct);
        try
        {
            var now = DateTimeOffset.UtcNow;
            slot = gate.NextSlot > now ? gate.NextSlot : now;
            gate.NextSlot = slot + interval;
        }
        finally
        {
            gate.Reservation.Release();
        }

        var wait = slot - DateTimeOffset.UtcNow;
        if (wait > TimeSpan.Zero)
        {
            if (DateTimeOffset.UtcNow + wait > deadline)
                throw RateLimitQueue.Full(log, companyId);
            await Task.Delay(wait, ct);
        }

        var remaining = deadline - DateTimeOffset.UtcNow;
        if (remaining <= TimeSpan.Zero
            || !await gate.Concurrent.WaitAsync(maxConcurrent, remaining, ct))
            throw RateLimitQueue.Full(log, companyId);
        try
        {
            remaining = deadline - DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.Zero
                || !await _global.WaitAsync(
                    limits.MaxConcurrentRequests, remaining, ct))
                throw RateLimitQueue.Full(log, companyId);
            try
            {
                return await operation(ct);
            }
            finally
            {
                _global.Release(limits.MaxConcurrentRequests);
            }
        }
        finally
        {
            gate.Concurrent.Release(maxConcurrent);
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

/// <summary>
/// Redis-backed limiter for several API instances sharing one limit
/// (Cache:Provider = "Redis"). Pacing state (next slot per company and
/// in-flight counters) lives in Redis; any Redis failure falls back to
/// the in-memory limiter for that call instead of breaking the request.
/// </summary>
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
                // Counter keys expire on their own; nothing to fix here.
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

/// <summary>
/// Decorator that puts every integration call through the rate limiter
/// — local/mock and real API alike, so no path (sync job, catalog
/// search, answers) bypasses the pacing.
/// </summary>
public sealed class RateLimitedMercadoLivreIntegrationService(
    IMercadoLivreIntegrationService inner,
    IMercadoLivreRateLimiter limiter) : IMercadoLivreIntegrationService
{
    public bool IsLocal => inner.IsLocal;

    public Task<CatalogSheetSearchResultDto> SearchCatalogSheetsAsync(
        string companyId, string query, int offset, int limit,
        CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.SearchCatalogSheetsAsync(
                companyId, query, offset, limit, token),
            ct);

    public Task<CompetitionDto> GetCompetitionAsync(
        SyncAdRow ad, CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            ad.CompanyId,
            token => inner.GetCompetitionAsync(ad, token),
            ct);

    public Task<(int Visits, int SalesCount)> GetAdMetricsAsync(
        SyncAdRow ad, CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            ad.CompanyId,
            token => inner.GetAdMetricsAsync(ad, token),
            ct);

    public Task<IReadOnlyList<QuestionRow>> FetchQuestionsAsync(
        string companyId, IReadOnlyList<SyncAdRow> ads,
        CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.FetchQuestionsAsync(companyId, ads, token),
            ct);

    public Task AnswerQuestionAsync(
        string companyId, string mlQuestionId, string answerText,
        CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.AnswerQuestionAsync(
                companyId, mlQuestionId, answerText, token),
            ct);

    public Task<decimal?> GetPriceSuggestionAsync(
        SyncAdRow ad, CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            ad.CompanyId,
            token => inner.GetPriceSuggestionAsync(ad, token),
            ct);

    public Task<PublishResult> PublishAdAsync(
        Ad ad, CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            ad.CompanyId,
            token => inner.PublishAdAsync(ad, token),
            ct);

    public Task<PublishResult> PauseAdAsync(
        string companyId, string mlId, CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.PauseAdAsync(companyId, mlId, token),
            ct);

    public Task<IReadOnlyList<string>> ListSellerItemIdsAsync(
        string companyId, CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.ListSellerItemIdsAsync(companyId, token),
            ct);

    public Task<IReadOnlyList<MlItemSnapshot>> GetItemsAsync(
        string companyId, IReadOnlyList<string> mlIds,
        CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.GetItemsAsync(companyId, mlIds, token),
            ct);

    public Task<MlItemSnapshot?> GetItemAsync(
        string companyId, string mlId, CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.GetItemAsync(companyId, mlId, token),
            ct);

    public Task<MlQuestionSnapshot?> GetQuestionAsync(
        string companyId, string mlQuestionId,
        CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.GetQuestionAsync(companyId, mlQuestionId, token),
            ct);
}
