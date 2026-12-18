namespace FarolMl.Domain.Interfaces;

public interface IFileService
{
    Task<StoredFileDto?> GetAsync(string key, CancellationToken ct = default);
}
