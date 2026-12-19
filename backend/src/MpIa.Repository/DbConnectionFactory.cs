using System.Data;
using Npgsql;
using Microsoft.Extensions.Configuration;
using MpIa.Domain;

using MpIa.Domain.Interfaces;

using MpIa.Repository.Base;

namespace MpIa.Repository;

public sealed class NpgsqlConnectionFactory(IConfiguration config) : IDbConnectionFactory
{
    private readonly string _connectionString =
        config.GetConnectionString("Postgres")
        ?? throw new InvalidOperationException(
            "ConnectionStrings:Postgres is not configured.");

    public IDbConnection Create() => new NpgsqlConnection(_connectionString);
}
