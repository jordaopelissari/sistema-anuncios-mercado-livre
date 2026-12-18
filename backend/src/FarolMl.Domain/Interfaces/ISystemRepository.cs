using System.Data;

namespace FarolMl.Domain.Interfaces;

public interface ISystemRepository
{
    Task<SystemCounts> GetCountsAsync(CancellationToken ct = default);
}
