using MpIa.Domain;

namespace MpIa.Api;

/// <summary>
/// Periodic Mercado Livre sync: visits, buyer questions and catalog
/// competition, collected through the integration selected by
/// MercadoLivre:UseLocalIntegration (local/mock by default). Interval
/// in MercadoLivre:SyncIntervalMinutes (default 10). A failed run logs
/// and waits for the next tick — it never takes the API down.
/// </summary>
public sealed class MercadoLivreSyncWorker(
    IServiceScopeFactory scopes,
    IConfiguration config,
    ILogger<MercadoLivreSyncWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var minutes = Math.Max(1,
            config.GetValue("MercadoLivre:SyncIntervalMinutes", 10));
        // First collection shortly after boot so the demo data and the
        // diagnostics exist before the first screen opens.
        try { await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken); }
        catch (TaskCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var sync = scope.ServiceProvider
                    .GetRequiredService<IMercadoLivreSyncService>();
                await sync.SyncAllCompaniesAsync(stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex,
                    "Mercado Livre sync failed; retrying next interval.");
            }
            try
            {
                await Task.Delay(TimeSpan.FromMinutes(minutes), stoppingToken);
            }
            catch (TaskCanceledException) { return; }
        }
    }
}
