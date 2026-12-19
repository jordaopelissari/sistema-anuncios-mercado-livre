namespace FarolMl.Domain.Interfaces;

public interface IMercadoLivreSyncService
{
    Task SyncAllCompaniesAsync(CancellationToken ct = default);
    Task SyncCompanyAsync(Guid companyId, CancellationToken ct = default);
}
