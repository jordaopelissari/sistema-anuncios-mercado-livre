using AutoMapper;
using MpIa.Domain;

using MpIa.Domain.Interfaces;

using MpIa.Repository.Base;

using MpIa.Repository.Entities;

namespace MpIa.Repository;

public sealed class SystemRepository(IDbConnectionFactory factory, IMapper mapper)
    : RepositoryBase(factory, mapper), ISystemRepository
{
    public async Task<SystemCounts> GetCountsAsync(CancellationToken ct = default)
    {
        var counts = await QueryFunctionSingleOrDefaultAsync<SystemCounts>(
            "SELECT * FROM sp_counts()", null, ct);
        return counts ?? new SystemCounts(0, 0, 0, 0, 0, 0, 0);
    }
}
