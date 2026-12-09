using Dapper;
using MpIa.Repository;

namespace MpIa.Api;

/// <summary>
/// Bootstrap do banco na subida da API (idempotente, sem apagar dados):
///   1. Espera o Postgres ficar pronto (a API pode subir antes dele).
///   2. Executa database/schema.sql (CREATE TABLE IF NOT EXISTS + upgrade
///      de volumes antigos + remoção das colunas do mock).
///   3. Executa database/procedures.sql (CREATE OR REPLACE em tudo).
///   4. Se não há nenhuma loja, executa database/seed.sql (todos os dados
///      de exemplo — 340 anúncios, 3 lojas, usuários, fotos base64).
///
/// Os mesmos três arquivos rodam no Docker via /docker-entrypoint-initdb.d
/// (primeira subida, volume vazio); aqui é a segunda via, que cobre
/// volume antigo e banco vazio fora do Docker.
/// </summary>
public static class DatabaseBootstrap
{
    public static async Task ExecutarAsync(IServiceProvider services, ILogger log)
    {
        using var escopo = services.CreateScope();
        var factory = escopo.ServiceProvider.GetRequiredService<IDbConnectionFactory>();
        var config = escopo.ServiceProvider.GetRequiredService<IConfiguration>();
        var pastaSql = config["Database:SqlPath"] ?? "database";

        var tentativas = 0;
        while (true)
        {
            tentativas++;
            try
            {
                using var conn = factory.Create();
                await conn.ExecuteAsync("SELECT 1");
                break;
            }
            catch (Exception ex) when (tentativas < 10)
            {
                log.LogWarning(ex,
                    "Banco ainda não pronto (tentativa {Tentativa}/10). Tentando de novo em 3s.",
                    tentativas);
                await Task.Delay(TimeSpan.FromSeconds(3));
            }
        }

        string LerSql(string nome)
        {
            var candidatos = new[]
            {
                Path.Combine(AppContext.BaseDirectory, pastaSql, nome),
                Path.Combine(AppContext.BaseDirectory, nome),
                Path.Combine(Directory.GetCurrentDirectory(), pastaSql, nome),
            };
            var caminho = candidatos.FirstOrDefault(File.Exists)
                ?? throw new FileNotFoundException(
                    $"Arquivo SQL não encontrado: {nome} (procurado em {string.Join(", ", candidatos)})");
            return File.ReadAllText(caminho);
        }

        using var conexao = factory.Create();
        await conexao.ExecuteAsync(LerSql("schema.sql"));
        log.LogInformation("Schema do banco aplicado (database/schema.sql).");
        await conexao.ExecuteAsync(LerSql("procedures.sql"));
        log.LogInformation("Stored procedures aplicadas (database/procedures.sql).");

        var lojas = await conexao.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM lojas");
        if (lojas == 0)
        {
            await conexao.ExecuteAsync(LerSql("seed.sql"));
            log.LogInformation("Banco semeado (database/seed.sql).");
        }
        else
        {
            log.LogInformation("Banco já tem {Lojas} lojas — seed não executado.", lojas);
        }
    }
}
