namespace FarolMl.Domain.Interfaces;

public interface ICompanyService
{
    Task<IReadOnlyList<CompanyResponseDto>> ListAsync(CancellationToken ct = default);
    Task<BannerDto> GetBannerAsync(string companyId, CancellationToken ct = default);
    Task UpdateBannerAsync(string companyId, UpdateBannerDto dto, CancellationToken ct = default);
    Task UploadLogoAsync(string companyId, UploadLogoDto dto, CancellationToken ct = default);
    Task<SaveManagerResponseDto> SaveManagerAsync(
        string companyId, string username, string email, CancellationToken ct = default);
    Task<(int WipedUsers, string GeneratedPassword, bool KeycloakProvisioned)> ReplaceManagerAsync(
        string companyId, string newUsername, CancellationToken ct = default);
    Task SetActiveAsync(string companyId, bool active, string reason, CancellationToken ct = default);

    Task SetPlanAsync(string companyId, string plan, CancellationToken ct = default);
    Task SetManagerDisabledAsync(string companyId, bool disabled, CancellationToken ct = default);
    Task<string> GenerateNewPasswordAsync(
        string username, string companyId, string role, CancellationToken ct = default);
}
