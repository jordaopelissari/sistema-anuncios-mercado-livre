using MpIa.Domain;

namespace MpIa.Api;

/// <summary>
/// Background Mercado Livre work, two loops:
/// - Webhook processing every few seconds (the fast reaction path):
///   events the receiver stored are processed per company, isolated.
/// - Periodic sync/reconciliation (MercadoLivre:SyncIntervalMinutes,
///   default 10): visits, questions, price_to_win and diagnostics —
///   the source of truth that catches whatever a webhook missed.
/// A failed run logs and waits for the next tick — it never takes the
/// API down, and one store failing never stops the others.
/// </summary>
public sealed class MercadoLivreSyncWorker(
    IServiceScopeFactory scopes,
    IConfiguration config,
    ILogger<MercadoLivreSyncWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.WhenAll(
            WebhookLoopAsync(stoppingToken),
            SyncLoopAsync(stoppingToken));
    }

    private async Task WebhookLoopAsync(CancellationToken stoppingToken)
    {
        var seconds = Math.Clamp(
            config.GetValue("MercadoLivre:WebhookPollSeconds", 15), 5, 300);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var connection = scope.ServiceProvider
                    .GetRequiredService<IMercadoLivreConnectionService>();
                await connection.ProcessWebhookEventsAsync(stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex,
                    "Processamento de webhooks falhou; tentando no próximo ciclo.");
            }
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(seconds), stoppingToken);
            }
            catch (TaskCanceledException) { return; }
        }
    }

    private async Task SyncLoopAsync(CancellationToken stoppingToken)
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
