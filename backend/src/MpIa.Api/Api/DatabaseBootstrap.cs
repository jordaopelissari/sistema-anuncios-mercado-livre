using Dapper;
using MpIa.Domain;

namespace MpIa.Api;

public static class DatabaseBootstrap
{
    public static async Task ExecuteAsync(IServiceProvider services, ILogger log)
    {

        DefaultTypeMap.MatchNamesWithUnderscores = true;

        using var scope = services.CreateScope();
        var factory = scope.ServiceProvider.GetRequiredService<IDbConnectionFactory>();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var sqlFolder = config["Database:SqlPath"] ?? "database";

        var attempts = 0;
        while (true)
        {
            attempts++;
            try
            {
                using var conn = factory.Create();
                await ((System.Data.Common.DbConnection)conn).OpenAsync();
                break;
            }
            catch (Exception ex) when (attempts < 10)
            {
                log.LogWarning(ex,
                    "Banco ainda não pronto (tentativa {Attempt}/10). Tentando de novo em 3s.",
                    attempts);
                await Task.Delay(TimeSpan.FromSeconds(3));
            }
        }

        string ReadSql(string name)
        {
            var candidates = new[]
            {
                Path.Combine(AppContext.BaseDirectory, sqlFolder, name),
                Path.Combine(AppContext.BaseDirectory, name),
                Path.Combine(Directory.GetCurrentDirectory(), sqlFolder, name),
            };
            var path = candidates.FirstOrDefault(File.Exists)
                ?? throw new FileNotFoundException(
                    $"Arquivo SQL não encontrado: {name} (procurado em {string.Join(", ", candidates)})");
            return File.ReadAllText(path);
        }

        using var connection = factory.Create();
        await connection.ExecuteAsync(ReadSql("schema.sql"));
        log.LogInformation("Schema do banco aplicado (database/schema.sql).");
        await connection.ExecuteAsync(ReadSql("procedures.sql"));
        log.LogInformation("Stored procedures aplicadas (database/procedures.sql).");

        var counts = await connection.QuerySingleOrDefaultAsync<SystemCounts>(
            "SELECT * FROM sp_counts()");
        var companies = counts?.Companies ?? 0;
        if (companies == 0)
        {
            await connection.ExecuteAsync(ReadSql("seed.sql"));
            log.LogInformation("Banco semeado (database/seed.sql).");
        }
        else
        {
            log.LogInformation("Banco já tem {Companies} companies — seed não executado.", companies);
        }
    }
}
