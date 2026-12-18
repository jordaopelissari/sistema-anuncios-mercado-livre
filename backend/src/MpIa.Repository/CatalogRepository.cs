using AutoMapper;
using MpIa.Domain;

using MpIa.Domain.Interfaces;

using MpIa.Repository.Base;

using MpIa.Repository.Entities;

namespace MpIa.Repository;

public sealed class CatalogRepository(IDbConnectionFactory factory, IMapper mapper)
    : RepositoryBase(factory, mapper), ICatalogRepository
{
    public Task<CatalogItemDto?> SearchAsync(string mode, string code, CancellationToken ct = default) =>
        QueryDtoAsync<CatalogItem, CatalogItemDto>(
            "SELECT * FROM sp_catalog_search(@p_mode, @p_code)",
            new { p_mode = mode, p_code = code }, ct);
}
