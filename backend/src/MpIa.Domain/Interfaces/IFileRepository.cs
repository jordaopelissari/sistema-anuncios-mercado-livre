using System.Data;

namespace MpIa.Domain.Interfaces;

public interface IFileRepository
{
    Task<StoredFile?> GetAsync(string key, CancellationToken ct = default);
    Task SaveAsync(StoredFile file, CancellationToken ct = default);
}
