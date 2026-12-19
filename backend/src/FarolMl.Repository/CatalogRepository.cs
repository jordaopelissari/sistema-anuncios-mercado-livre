using AutoMapper;
using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

using FarolMl.Repository.Base;

using FarolMl.Repository.Entities;

namespace FarolMl.Repository;

public sealed class CatalogRepository(IDbConnectionFactory factory, IMapper mapper)
    : RepositoryBase(factory, mapper), ICatalogRepository
{
    public Task<CatalogItemDto?> SearchAsync(string mode, string code, CancellationToken ct = default) =>
        QueryDtoAsync<CatalogItem, CatalogItemDto>(
            "SELECT * FROM sp_catalog_search(@p_mode, @p_code)",
            new { p_mode = mode, p_code = code }, ct);
}
