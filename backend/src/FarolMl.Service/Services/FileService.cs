using FarolMl.Domain;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.Services;

public sealed class FileService(IFileRepository files) : IFileService
{
    public Task<StoredFileDto?> GetAsync(
        string key, CancellationToken ct = default) =>
        files.GetAsync(key, ct);
}
