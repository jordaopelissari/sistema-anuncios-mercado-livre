using MpIa.Domain;

using MpIa.Domain.Interfaces;

using MpIa.Repository.Base;

namespace MpIa.Repository;

public sealed class FileRepository(IDbConnectionFactory factory)
    : RepositoryBase(factory), IFileRepository
{
    public Task<StoredFile?> GetAsync(string key, CancellationToken ct = default) =>
        QueryFunctionSingleOrDefaultAsync<StoredFile>(
            "SELECT * FROM sp_file_get(@p_key)", new { p_key = key }, ct);

    public Task SaveAsync(StoredFile file, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_file_save(@p_key, @p_mime, @p_base64, @p_updated_at)",
            new
            {
                p_key = file.Key, p_mime = file.MimeType, p_base64 = file.ContentBase64,
                p_updated_at = file.UpdatedAt,
            }, ct);
}
