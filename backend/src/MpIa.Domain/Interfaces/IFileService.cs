namespace MpIa.Domain.Interfaces;

public interface IFileService
{
    Task<StoredFile?> GetAsync(string key, CancellationToken ct = default);
}
