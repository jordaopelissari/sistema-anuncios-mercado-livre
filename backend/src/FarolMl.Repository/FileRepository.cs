using AutoMapper;
using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

using FarolMl.Repository.Base;

using FarolMl.Repository.Entities;

namespace FarolMl.Repository;

public sealed class FileRepository(IDbConnectionFactory factory, IMapper mapper)
    : RepositoryBase(factory, mapper), IFileRepository
{
    public Task<StoredFileDto?> GetAsync(Guid key, CancellationToken ct = default) =>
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

    public Task SetExternalUrlAsync(
        Guid key, string externalUrl, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_file_set_external_url(@p_key, @p_external_url, @p_updated_at)",
            new
            {
                p_key = key, p_external_url = externalUrl,
                p_updated_at = DateTime.UtcNow,
            }, ct);
}
