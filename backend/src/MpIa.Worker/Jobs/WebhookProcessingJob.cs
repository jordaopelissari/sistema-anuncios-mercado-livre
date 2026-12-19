using MpIa.Domain.Interfaces;
using Quartz;

namespace MpIa.Worker.Jobs;

[DisallowConcurrentExecution]
public sealed class WebhookProcessingJob(IServiceScopeFactory scopes) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        await using var scope = scopes.CreateAsyncScope();
        var connection = scope.ServiceProvider
            .GetRequiredService<IMercadoLivreConnectionService>();
        await connection.ProcessWebhookEventsAsync(context.CancellationToken);
    }
}
