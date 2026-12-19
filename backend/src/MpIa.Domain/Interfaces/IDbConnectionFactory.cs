using System.Data;

namespace MpIa.Domain.Interfaces;

public interface IDbConnectionFactory
{
    IDbConnection Create();
}
