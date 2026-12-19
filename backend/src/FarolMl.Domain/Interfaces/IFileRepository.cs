using System.Data;

namespace FarolMl.Domain.Interfaces;

public interface IFileRepository
{
    Task<StoredFileDto?> GetAsync(string key, CancellationToken ct = default);
    Task SaveAsync(StoredFileDto file, CancellationToken ct = default);
}
