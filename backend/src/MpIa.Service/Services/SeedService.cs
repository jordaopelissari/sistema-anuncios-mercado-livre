using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MpIa.Domain;
using MpIa.Domain.Interfaces;

namespace MpIa.Service.Services;

public sealed class SeedService(
    IDbConnectionFactory factory,
    IConfiguration config,
    ILogger<SeedService> log) : ISeedService
{
    public bool MockEnabled =>
        config.GetValue("MercadoLivre:UseLocalIntegration", true);

    public async Task SeedAsync(CancellationToken ct = default)
    {
        if (!MockEnabled)
        {
            log.LogInformation(
                "Integração real ativa: seed de exemplo não executado.");
            return;
        }
        using var connection = factory.Create();
        var counts = await connection.QuerySingleOrDefaultAsync<SystemCounts>(
            new CommandDefinition(
                "SELECT * FROM sp_counts()", cancellationToken: ct));
        if ((counts?.Companies ?? 0) > 0)
        {
            log.LogInformation(
                "Banco já tem {Companies} companies: seed não executado.",
                counts!.Companies);
            return;
        }
        await connection.ExecuteAsync(new CommandDefinition(
            SqlFiles.Read(config, "seed.sql"), cancellationToken: ct));
        log.LogInformation("Banco semeado (database/seed.sql).");
    }
}
