using FarolMl.Domain;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.Services;

public sealed class FileService(IFileRepository files) : IFileService
{
    private const int MaxImageBytes = 8 * 1024 * 1024;

    public Task<StoredFileDto?> GetAsync(
        Guid key, CancellationToken ct = default) =>
        files.GetAsync(key, ct);

    public async Task<Guid> SaveImageAsync(
        string dataBase64, string mimeType,
        CancellationToken ct = default)
    {
        var mime = mimeType.Trim().ToLowerInvariant();
        if (mime is not ("image/jpeg" or "image/png" or "image/webp"))
            throw new AppException(
                "A foto precisa ser JPEG, PNG ou WebP.");
        byte[] bytes;
        try { bytes = Convert.FromBase64String(dataBase64); }
        catch (FormatException)
        {
            throw new AppException("A foto enviada está inválida.");
        }
        if (bytes.Length == 0 || bytes.Length > MaxImageBytes)
            throw new AppException(
                "A foto precisa ter até 8 MB.");
        if (!HasImageSignature(bytes, mime))
            throw new AppException(
                "O arquivo enviado não é uma imagem válida.");
        var key = Guid.CreateVersion7();
        await files.SaveAsync(new StoredFileDto
        {
            Key = key,
            MimeType = mime,
            ContentBase64 = Convert.ToBase64String(bytes),
            UpdatedAt = DateTime.UtcNow,
        }, ct);
        return key;
    }

    private static bool HasImageSignature(byte[] bytes, string mime) =>
        mime switch
        {
            "image/jpeg" => bytes.Length > 3
                && bytes[0] == 0xFF && bytes[1] == 0xD8
                && bytes[2] == 0xFF,
            "image/png" => bytes.Length > 8
                && bytes[0] == 0x89 && bytes[1] == 0x50
                && bytes[2] == 0x4E && bytes[3] == 0x47,
            "image/webp" => bytes.Length > 12
                && bytes[0] == (byte)'R' && bytes[1] == (byte)'I'
                && bytes[2] == (byte)'F' && bytes[3] == (byte)'F'
                && bytes[8] == (byte)'W' && bytes[9] == (byte)'E'
                && bytes[10] == (byte)'B' && bytes[11] == (byte)'P',
            _ => false,
        };
}
