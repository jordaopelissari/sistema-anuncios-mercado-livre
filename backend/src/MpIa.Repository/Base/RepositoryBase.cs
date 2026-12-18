using System.Data;
using Dapper;
using MpIa.Domain;

using MpIa.Domain.Interfaces;

namespace MpIa.Repository.Base;

public abstract class RepositoryBase(IDbConnectionFactory factory)
{
    static RepositoryBase()
    {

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
