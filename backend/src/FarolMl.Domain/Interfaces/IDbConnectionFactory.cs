using System.Data;

namespace FarolMl.Domain.Interfaces;

public interface IDbConnectionFactory
{
    IDbConnection Create();
}
