using MpIa.Domain;

namespace MpIa.Api;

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
