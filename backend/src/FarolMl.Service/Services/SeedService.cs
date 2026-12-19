using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.Services;

public sealed class SeedService(
    IDbConnectionFactory factory,
    IConfiguration config,
    ILogger<SeedService> log) : ISeedService
{
    public bool MockEnabled =>
        config.GetValue("MercadoLivre:UseLocalIntegration", true);

    public async Task SeedAsync(CancellationToken ct = default)
    {
        using var connection = factory.Create();
        if (!MockEnabled)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "CALL sp_mock_cleanup()", cancellationToken: ct));
            log.LogInformation(
                "Mock desligado: lojas mock removidas, "
                + "dado real e admins da plataforma mantidos.");
            return;
        }
        var mockCompanies = await connection.ExecuteScalarAsync<long>(
            new CommandDefinition(
                "SELECT sp_mock_companies_count()",
                cancellationToken: ct));
        if (mockCompanies > 0)
        {
            log.LogInformation(
                "Mock ligado e já populado ({Companies} lojas mock): "
                + "seed não executado.", mockCompanies);
            return;
        }
        await connection.ExecuteAsync(new CommandDefinition(
            SqlFiles.Read(config, "seed.sql"), cancellationToken: ct));
        log.LogInformation("Mock ligado: banco populado (database/seed.sql).");
    }
}
