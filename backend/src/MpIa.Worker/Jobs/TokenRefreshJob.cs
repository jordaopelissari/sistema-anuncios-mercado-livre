using MpIa.Domain.Interfaces;
using Quartz;

namespace MpIa.Worker.Jobs;

[DisallowConcurrentExecution]
public sealed class TokenRefreshJob(IServiceScopeFactory scopes) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        await using var scope = scopes.CreateAsyncScope();
        var connection = scope.ServiceProvider
            .GetRequiredService<IMercadoLivreConnectionService>();
        await connection.RefreshTokensAsync(context.CancellationToken);
    }
}
