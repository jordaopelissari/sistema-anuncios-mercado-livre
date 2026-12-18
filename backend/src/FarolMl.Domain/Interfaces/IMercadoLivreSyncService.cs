namespace FarolMl.Domain.Interfaces;

public interface IMercadoLivreSyncService
{
    Task SyncAllCompaniesAsync(CancellationToken ct = default);
    Task SyncCompanyAsync(string companyId, CancellationToken ct = default);
}
