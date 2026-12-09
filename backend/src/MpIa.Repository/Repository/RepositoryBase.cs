using System.Data;
using Dapper;

namespace MpIa.Repository;

/// <summary>
/// A base reutilizável de todos os repositórios: a mecânica de chamar
/// rotina armazenada via Dapper vive SÓ aqui.
///
/// Convenções:
/// - Consultas: <c>SELECT * FROM sp_nome(@param, ...)</c> — as rotinas de
///   leitura são FUNCTIONs (o Postgres não devolve result set de
///   PROCEDURE sem refcursor).
/// - Comandos: <c>CALL sp_nome(@param, ...)</c> — as rotinas de escrita
///   são PROCEDUREs; valores de volta (ex.: o id criado) usam parâmetro
///   INOUT e são lidos do <see cref="DynamicParameters"/> depois.
/// - Nomes snake_case do banco (loja_id, template_versao) casam com as
///   propriedades PascalCase das entidades (LojaId, TemplateVersao):
///   <see cref="Dapper.DefaultTypeMap.MatchNamesWithUnderscores"/>.
/// - Nenhum SQL de negócio aqui: só o nome da rotina e os parâmetros.
///   O SQL mora em database/procedures.sql.
/// </summary>
public abstract class RepositoryBase(IDbConnectionFactory factory)
{
    static RepositoryBase()
    {
        // loja_id -> LojaId, template_versao -> TemplateVersao, ...
        DefaultTypeMap.MatchNamesWithUnderscores = true;
    }

    protected IDbConnectionFactory Factory { get; } = factory;

    protected async Task<IEnumerable<T>> QueryFunctionAsync<T>(
        string sql, object? param = null, CancellationToken ct = default)
    {
        using var conn = Factory.Create();
        return await conn.QueryAsync<T>(
            new CommandDefinition(sql, param, commandType: CommandType.Text,
                cancellationToken: ct));
    }

    protected async Task<T?> QueryFunctionSingleOrDefaultAsync<T>(
        string sql, object? param = null, CancellationToken ct = default)
    {
        using var conn = Factory.Create();
        return await conn.QuerySingleOrDefaultAsync<T>(
            new CommandDefinition(sql, param, commandType: CommandType.Text,
                cancellationToken: ct));
    }

    protected async Task<T> QueryFunctionScalarAsync<T>(
        string sql, object? param = null, CancellationToken ct = default)
    {
        using var conn = Factory.Create();
        return (await conn.ExecuteScalarAsync<T>(
            new CommandDefinition(sql, param, commandType: CommandType.Text,
                cancellationToken: ct)))!;
    }

    /// <summary>Executa uma PROCEDURE (CALL). Parâmetros INOUT voltam
    /// preenchidos no próprio <paramref name="parameters"/> quando ele é
    /// um <see cref="DynamicParameters"/>; objetos anônimos também são
    /// aceitos (o Dapper os lê como parâmetros de entrada).</summary>
    protected async Task ExecuteProcedureAsync(
        string sql, object? parameters = null,
        CancellationToken ct = default)
    {
        using var conn = Factory.Create();
        await conn.ExecuteAsync(
            new CommandDefinition(sql, parameters,
                commandType: CommandType.Text, cancellationToken: ct));
    }
}
