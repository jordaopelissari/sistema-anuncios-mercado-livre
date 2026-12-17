using System.Data;
using Npgsql;
using Microsoft.Extensions.Configuration;
using MpIa.Domain;

namespace MpIa.Repository;

/// <summary>Opens connections to PostgreSQL. The connection string comes
/// from <c>ConnectionStrings:Postgres</c> (appsettings or the
/// <c>ConnectionStrings__Postgres</c> environment variable, as in the
/// compose files).</summary>
public sealed class NpgsqlConnectionFactory(IConfiguration config) : IDbConnectionFactory
{
    private readonly string _connectionString =
        config.GetConnectionString("Postgres")
        ?? throw new InvalidOperationException(
            "ConnectionStrings:Postgres is not configured.");

    public IDbConnection Create() => new NpgsqlConnection(_connectionString);
}
