using System.Data;
using Npgsql;
using Microsoft.Extensions.Configuration;
using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

using FarolMl.Repository.Base;

namespace FarolMl.Repository;

public sealed class NpgsqlConnectionFactory(IConfiguration config) : IDbConnectionFactory
{
    private readonly string _connectionString =
        config.GetConnectionString("Postgres")
        ?? throw new InvalidOperationException(
            "ConnectionStrings:Postgres is not configured.");

    public IDbConnection Create() => new NpgsqlConnection(_connectionString);
}
