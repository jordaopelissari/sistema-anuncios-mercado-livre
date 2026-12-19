using System.Data;

namespace FarolMl.Domain.Interfaces;

public interface ICatalogRepository
{
    Task<CatalogItemDto?> SearchAsync(string mode, string code, CancellationToken ct = default);
}
