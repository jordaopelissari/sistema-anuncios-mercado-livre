using FarolMl.Domain.Interfaces;
using Quartz;

namespace FarolMl.Worker.Jobs;

[DisallowConcurrentExecution]
public sealed class ImportJob(IServiceScopeFactory scopes) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        await using var scope = scopes.CreateAsyncScope();
        var connection = scope.ServiceProvider
            .GetRequiredService<IMercadoLivreConnectionService>();
        await connection.RunNextImportAsync(context.CancellationToken);
    }
}
