namespace FarolMl.Domain.Interfaces;

public interface IFileService
{
    Task<StoredFileDto?> GetAsync(Guid key, CancellationToken ct = default);
}
