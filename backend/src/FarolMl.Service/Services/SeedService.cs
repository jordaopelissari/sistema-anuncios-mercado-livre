using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.Services;

public sealed class SeedService(
    IDbConnectionFactory factory,
    ISystemRepository system,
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
        var counts = await system.GetCountsAsync(ct);
        if (counts.Companies > 0)
        {
            log.LogInformation(
                "Banco já tem {Companies} companies: seed não executado.",
                counts.Companies);
            return;
        }
        using var connection = factory.Create();
        await connection.ExecuteAsync(new CommandDefinition(
            SqlFiles.Read(config, "seed.sql"), cancellationToken: ct));
        log.LogInformation("Banco semeado (database/seed.sql).");
    }
}
