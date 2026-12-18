namespace MpIa.Domain.Interfaces;

public interface ISignupRepository
{
    Task<bool> CreateCompanyAsync(
        Company company, UserPermission permission, string passwordHash,
        DateTime now, CancellationToken ct = default);
}
