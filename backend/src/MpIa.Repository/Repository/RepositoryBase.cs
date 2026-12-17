using System.Data;
using Dapper;
using MpIa.Domain;

namespace MpIa.Repository;

/// <summary>
/// The reusable base of all repositories: the mechanics of calling a
/// stored routine via Dapper live ONLY here.
///
/// Conventions:
/// - Queries: <c>SELECT * FROM sp_name(@param, ...)</c> — the read
///   routines are FUNCTIONs (Postgres does not return a result set from
///   a PROCEDURE without a refcursor).
/// - Commands: <c>CALL sp_name(@param, ...)</c> — the write routines
///   are PROCEDUREs; return values (e.g.: the created id) use an INOUT
///   parameter, read back from the <see cref="DynamicParameters"/> after.
/// - Database snake_case names (company_id, template_version) match the
///   entities' PascalCase properties (CompanyId, TemplateVersion):
///   <see cref="Dapper.DefaultTypeMap.MatchNamesWithUnderscores"/>.
/// - No business SQL here: only the routine name and the parameters.
///   The SQL lives in database/procedures.sql.
/// </summary>
public abstract class RepositoryBase(IDbConnectionFactory factory)
{
    static RepositoryBase()
    {
        // company_id -> CompanyId, template_version -> TemplateVersion, ...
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

    /// <summary>Executes a PROCEDURE (CALL). INOUT parameters come back
    /// filled in <paramref name="parameters"/> itself when it is a
    /// <see cref="DynamicParameters"/>; anonymous objects are also
    /// accepted (Dapper reads them as input parameters).</summary>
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
