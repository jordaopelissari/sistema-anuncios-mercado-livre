namespace FarolMl.Domain.Interfaces;

public interface ISignupRepository
{
    Task<bool> CreateCompanyAsync(
        CompanyDto company, UserPermissionDto permission, string passwordHash,
        DateTime now, CancellationToken ct = default);
}
