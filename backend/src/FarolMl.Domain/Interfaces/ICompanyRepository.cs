using System.Data;

namespace FarolMl.Domain.Interfaces;

public interface ICompanyRepository
{
    Task<IReadOnlyList<CompanyDto>> ListAsync(CancellationToken ct = default);
    Task<CompanyDto?> GetAsync(Guid id, CancellationToken ct = default);
    Task CreateAsync(CompanyDto company, CancellationToken ct = default);
    Task UpdateAsync(CompanyDto company, CancellationToken ct = default);
    Task UpdateSettingsAsync(CompanyDto company, CancellationToken ct = default);
    Task SetPlanAsync(Guid companyId, string plan, DateTime now,
        CancellationToken ct = default);

    Task<bool> IsSignupEmailTakenAsync(string email,
        CancellationToken ct = default);
    Task DeletePermissionsAsync(Guid companyId, CancellationToken ct = default);
}
