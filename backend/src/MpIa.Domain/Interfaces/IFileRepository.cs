using System.Data;

namespace MpIa.Domain.Interfaces;

public interface IFileRepository
{
    Task<StoredFileDto?> GetAsync(string key, CancellationToken ct = default);
    Task SaveAsync(StoredFileDto file, CancellationToken ct = default);
}
