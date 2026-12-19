using System.Data;
using AutoMapper;
using Dapper;
using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Repository.Base;

public abstract class RepositoryBase(IDbConnectionFactory factory, IMapper mapper)
{
    static RepositoryBase()
    {

        DefaultTypeMap.MatchNamesWithUnderscores = true;
    }

    protected IDbConnectionFactory Factory { get; } = factory;

    protected IMapper Mapper { get; } = mapper;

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

    protected async Task<TDto?> QueryDtoAsync<TEntity, TDto>(
        string sql, object? param = null, CancellationToken ct = default)
        where TDto : class
    {
        var entity = await QueryFunctionSingleOrDefaultAsync<TEntity>(
            sql, param, ct);
        return entity is null ? null : Mapper.Map<TDto>(entity);
    }

    protected async Task<IReadOnlyList<TDto>> QueryDtosAsync<TEntity, TDto>(
        string sql, object? param = null, CancellationToken ct = default)
    {
        var entities = await QueryFunctionAsync<TEntity>(sql, param, ct);
        return Mapper.Map<List<TDto>>(entities);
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
