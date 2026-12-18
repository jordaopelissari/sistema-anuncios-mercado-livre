using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.Services;

public sealed class DatabaseBootstrapService(
    IDbConnectionFactory factory,
    ISeedService seed,
    IConfiguration config,
    ILogger<DatabaseBootstrapService> log) : IDatabaseBootstrapService
{
    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        DefaultTypeMap.MatchNamesWithUnderscores = true;
        await WaitForDatabaseAsync(ct);
        using var connection = factory.Create();
        await connection.ExecuteAsync(new CommandDefinition(
            "SELECT pg_advisory_lock(727272)", cancellationToken: ct));
        try
        {
            await connection.ExecuteAsync(new CommandDefinition(
                SqlFiles.Read(config, "schema.sql"), cancellationToken: ct));
            log.LogInformation("Schema do banco aplicado (database/schema.sql).");
            await connection.ExecuteAsync(new CommandDefinition(
                SqlFiles.Read(config, "procedures.sql"), cancellationToken: ct));
            log.LogInformation("Stored procedures aplicadas (database/procedures.sql).");
            await connection.ExecuteAsync(new CommandDefinition(
                SqlFiles.Read(config, "quartz.sql"), cancellationToken: ct));
            log.LogInformation("Tabelas do Quartz aplicadas (database/quartz.sql).");
            await seed.SeedAsync(ct);
        }
        finally
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "SELECT pg_advisory_unlock(727272)",
                cancellationToken: CancellationToken.None));
        }
    }

    private async Task WaitForDatabaseAsync(CancellationToken ct)
    {
        var attempts = 0;
        while (true)
        {
            attempts++;
            try
            {
                using var connection = factory.Create();
                await ((System.Data.Common.DbConnection)connection)
                    .OpenAsync(ct);
                return;
            }
            catch (Exception ex) when (attempts < 10)
            {
                log.LogWarning(ex,
                    "Banco ainda não pronto (tentativa {Attempt}/10). Tentando de novo em 3s.",
                    attempts);
                await Task.Delay(TimeSpan.FromSeconds(3), ct);
            }
        }
    }
}
