using System.Collections.Concurrent;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using FarolMl.Domain;
using StackExchange.Redis;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.ExternalServices.MercadoLivre;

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
