using System.Data;

namespace MpIa.Domain.Interfaces;

public interface ISystemRepository
{
    Task<SystemCounts> GetCountsAsync(CancellationToken ct = default);
}
