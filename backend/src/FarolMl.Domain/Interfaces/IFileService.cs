namespace FarolMl.Domain.Interfaces;

public interface IFileService
{
    Task<StoredFileDto?> GetAsync(Guid key, CancellationToken ct = default);
    Task<Guid> SaveImageAsync(
        string dataBase64, string mimeType,
        CancellationToken ct = default);
}
