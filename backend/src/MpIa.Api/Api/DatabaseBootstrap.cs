using Dapper;
using MpIa.Domain;

namespace MpIa.Api;

/// <summary>
/// Database bootstrap on API startup (idempotent, never deletes data):
///   1. Waits for Postgres to be ready (the API may come up before it).
///   2. Runs database/schema.sql (CREATE TABLE IF NOT EXISTS + upgrade
///      of old volumes + removal of the mock columns).
///   3. Runs database/procedures.sql (CREATE OR REPLACE on everything).
///   4. If there is no company at all, runs database/seed.sql (all the
///      example data — 340 ads, 3 companies, users, base64 photos).
///
/// The same three files run in Docker via /docker-entrypoint-initdb.d
/// (first boot, empty volume); this is the second path, covering old
/// volumes and empty databases outside Docker.
/// </summary>
public static class DatabaseBootstrap
{
    public static async Task ExecuteAsync(IServiceProvider services, ILogger log)
    {
        // snake_case columns (catalog_items) must match PascalCase
        // properties (CatalogItems) for Dapper materialization. The flag
        // also lives in RepositoryBase's static constructor, but that has
        // not run yet at bootstrap time — without this, sp_counts fails
        // to materialize SystemCounts and the API crash-loops on startup.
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
