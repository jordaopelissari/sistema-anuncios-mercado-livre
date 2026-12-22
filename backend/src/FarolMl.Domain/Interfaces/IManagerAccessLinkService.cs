namespace FarolMl.Domain.Interfaces;

public interface IManagerAccessLinkService
{
    Task<ManagerAccessLinkDto> CreateAsync(
        Guid companyId, string createdBy,
        CancellationToken ct = default);
    Task<ManagerAccessSessionDto> ConsumeAsync(
        string token, CancellationToken ct = default);
}
