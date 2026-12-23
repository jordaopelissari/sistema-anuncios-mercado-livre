namespace FarolMl.Domain.Interfaces;

public interface ICompanyService
{
    Task<IReadOnlyList<CompanyResponseDto>> ListAsync(CancellationToken ct = default);
    Task<CreateCompanyResponseDto> CreateAsync(
        CreateCompanyRequestDto dto, CancellationToken ct = default);
    Task<BannerDto> GetBannerAsync(Guid companyId, CancellationToken ct = default);
    Task UpdateBannerAsync(Guid companyId, UpdateBannerDto dto, CancellationToken ct = default);
    Task UploadLogoAsync(Guid companyId, UploadLogoDto dto, CancellationToken ct = default);
    Task<ResetManagerPasswordResponseDto> ResetManagerPasswordAsync(
        Guid companyId, CancellationToken ct = default);
    Task<SaveManagerResponseDto> SaveManagerAsync(
        Guid companyId, string username, string email, CancellationToken ct = default);
    Task<(int WipedUsers, string GeneratedPassword, bool KeycloakProvisioned,
        IReadOnlyList<string> RemovedUsernames)> ReplaceManagerAsync(
        Guid companyId, string newUsername, CancellationToken ct = default);
    Task<IReadOnlyList<string>> SetActiveAsync(
        Guid companyId, bool active, string reason,
        bool removeMercadoLivreLink = false,
        CancellationToken ct = default);

    Task SetPlanAsync(Guid companyId, string plan, CancellationToken ct = default);
    Task<string> SetManagerDisabledAsync(
        Guid companyId, bool disabled, CancellationToken ct = default);
    Task<string> GenerateNewPasswordAsync(
        string username, Guid companyId, string role, CancellationToken ct = default);
}
