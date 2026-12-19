using AutoMapper;
using MpIa.Domain;

using MpIa.Domain.Interfaces;

using MpIa.Repository.Base;

using MpIa.Repository.Entities;

namespace MpIa.Repository;

public sealed class FileRepository(IDbConnectionFactory factory, IMapper mapper)
    : RepositoryBase(factory, mapper), IFileRepository
{
    public Task<StoredFileDto?> GetAsync(string key, CancellationToken ct = default) =>
        QueryDtoAsync<StoredFile, StoredFileDto>(
            "SELECT * FROM sp_file_get(@p_key)", new { p_key = key }, ct);

    public Task SaveAsync(StoredFileDto file, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_file_save(@p_key, @p_mime, @p_base64, @p_updated_at)",
            new
            {
                p_key = file.Key, p_mime = file.MimeType, p_base64 = file.ContentBase64,
                p_updated_at = file.UpdatedAt,
            }, ct);
}
