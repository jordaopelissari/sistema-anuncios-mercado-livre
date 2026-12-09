using System.Data;
using Npgsql;
using Microsoft.Extensions.Configuration;

namespace MpIa.Repository;

/// <summary>Abre conexões com o PostgreSQL. A connection string vem de
/// <c>ConnectionStrings:Postgres</c> (appsettings ou variável de ambiente
/// <c>ConnectionStrings__Postgres</c>, como no compose).</summary>
public interface IDbConnectionFactory
{
    IDbConnection Create();
}

public sealed class NpgsqlConnectionFactory(IConfiguration config) : IDbConnectionFactory
{
    private readonly string _connectionString =
        config.GetConnectionString("Postgres")
        ?? throw new InvalidOperationException(
            "ConnectionStrings:Postgres não configurada.");

    public IDbConnection Create() => new NpgsqlConnection(_connectionString);
}
