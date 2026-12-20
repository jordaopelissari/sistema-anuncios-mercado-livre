using FarolMl.Domain.Interfaces;
using Quartz;

namespace FarolMl.Worker.Jobs;

[DisallowConcurrentExecution]
public sealed class OutboxProcessingJob(IServiceScopeFactory scopes) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        await using var scope = scopes.CreateAsyncScope();
        var outbox = scope.ServiceProvider
            .GetRequiredService<IMercadoLivreOutboxService>();
        await outbox.ProcessCommandsAsync(context.CancellationToken);
    }
}
