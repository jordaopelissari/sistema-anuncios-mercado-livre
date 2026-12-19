using System.Collections.Concurrent;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using FarolMl.Domain;
using StackExchange.Redis;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.ExternalServices.MercadoLivre;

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
