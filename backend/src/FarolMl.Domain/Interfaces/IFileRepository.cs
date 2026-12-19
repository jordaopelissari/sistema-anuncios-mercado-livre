using System.Data;

namespace FarolMl.Domain.Interfaces;

public interface IFileRepository
{
    Task<StoredFileDto?> GetAsync(Guid key, CancellationToken ct = default);
    Task SaveAsync(StoredFileDto file, CancellationToken ct = default);
    Task SetExternalUrlAsync(
        Guid key, string externalUrl, CancellationToken ct = default);
}
