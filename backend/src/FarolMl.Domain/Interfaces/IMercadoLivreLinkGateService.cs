namespace FarolMl.Domain.Interfaces;

public interface IMercadoLivreLinkGateService
{
    Task<MlLinkGateDto> GetGateAsync(
        Guid companyId, CancellationToken ct = default);
    Task InvalidateAsync(
        Guid companyId, CancellationToken ct = default);
}
