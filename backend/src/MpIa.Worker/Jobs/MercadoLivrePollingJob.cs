using MpIa.Domain.Interfaces;
using Quartz;

namespace MpIa.Worker.Jobs;

[DisallowConcurrentExecution]
public sealed class MercadoLivrePollingJob(IServiceScopeFactory scopes) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        await using var scope = scopes.CreateAsyncScope();
        var sync = scope.ServiceProvider
            .GetRequiredService<IMercadoLivreSyncService>();
        await sync.SyncAllCompaniesAsync(context.CancellationToken);
    }
}
