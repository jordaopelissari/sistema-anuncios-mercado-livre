using System.Data;

namespace MpIa.Domain.Interfaces;

public interface ICompanyRepository
{
    Task<IReadOnlyList<Company>> ListAsync(CancellationToken ct = default);
    Task<Company?> GetAsync(string id, CancellationToken ct = default);
    Task CreateAsync(Company company, CancellationToken ct = default);
    Task UpdateAsync(Company company, CancellationToken ct = default);
    Task SetPlanAsync(string companyId, string plan, DateTime now,
        CancellationToken ct = default);

    Task<bool> IsSignupEmailTakenAsync(string email,
        CancellationToken ct = default);
    Task DeletePermissionsAsync(string companyId, CancellationToken ct = default);
}
