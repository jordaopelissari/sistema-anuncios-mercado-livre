using MpIa.Domain;

using MpIa.Domain.Interfaces;

using MpIa.Repository.Base;

namespace MpIa.Repository;

public sealed class CatalogRepository(IDbConnectionFactory factory)
    : RepositoryBase(factory), ICatalogRepository
{
    public Task<CatalogItem?> SearchAsync(string mode, string code, CancellationToken ct = default) =>
        QueryFunctionSingleOrDefaultAsync<CatalogItem>(
            "SELECT * FROM sp_catalog_search(@p_mode, @p_code)",
            new { p_mode = mode, p_code = code }, ct);
}
