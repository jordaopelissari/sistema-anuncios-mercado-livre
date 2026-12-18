using System.Data;

namespace MpIa.Domain.Interfaces;

public interface ICatalogRepository
{
    Task<CatalogItem?> SearchAsync(string mode, string code, CancellationToken ct = default);
}
