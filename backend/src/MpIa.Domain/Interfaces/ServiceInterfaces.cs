namespace MpIa.Domain;

// ─────────────────────────────────────────────────────────────────────────────
// Service interfaces. Controllers depend on these contracts; the Service
// project implements them. The external services (Mercado Livre and the
// cataloging AI) are simulated in the MVP behind these same interfaces.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>Result of a publish/update attempt on Mercado Livre.</summary>
public record PublishResult(bool Updated, string MlId, string Message);

/// <summary>Result of a catalog identification (photo/SKU).</summary>
public record IdentificationResult(
    string Title, double Confidence, bool NeedsSecondOpinion,
    string PartNumber, string Oem, string Note);

public interface IMercadoLibreService
{
    /// <summary>Publishes/updates an ad on ML (simulated: generates an MLB and syncs).</summary>
    Task<PublishResult> PublishAsync(string title, decimal? price);
    /// <summary>Price comparables on ML (simulated: deviates from the saved market price).</summary>
    Task<(decimal Market, int Comparables)> ComparePriceAsync(int adId, decimal currentPrice, decimal? savedMarketPrice);
}

public interface ICatalogAiService
{
    Task<IdentificationResult> IdentifyAsync(string photoKey, string sku);
}

public interface IAdService
{
    Task<ListAdsResponseDto> ListAsync(
        string companyId, string stage, string search, string sort,
        int offset, int? limit, CancellationToken ct = default);
    Task<AdDto> GetAsync(int id, CancellationToken ct = default);
    Task<int> CreateAsync(AdUpsertDto dto, CancellationToken ct = default);
    Task UpdateAsync(int id, AdUpsertDto dto, CancellationToken ct = default);
    Task ChangeStageAsync(int id, string stage, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
    Task<int> SeedExampleAsync(string companyId, CancellationToken ct = default);
    Task<(int Added, int Total)> SeedUnionCatalog300Async(CancellationToken ct = default);
}

public interface ICompanyService
{
    Task<IReadOnlyList<CompanyDto>> ListAsync(CancellationToken ct = default);
    Task<BannerDto> GetBannerAsync(string companyId, CancellationToken ct = default);
    Task UpdateBannerAsync(string companyId, UpdateBannerDto dto, CancellationToken ct = default);
    Task UploadLogoAsync(string companyId, UploadLogoDto dto, CancellationToken ct = default);
    Task<SaveManagerResponseDto> SaveManagerAsync(
        string companyId, string username, string email, CancellationToken ct = default);
    Task<(int WipedUsers, string GeneratedPassword, bool KeycloakProvisioned)> ReplaceManagerAsync(
        string companyId, string newUsername, CancellationToken ct = default);
    Task SetActiveAsync(string companyId, bool active, string reason, CancellationToken ct = default);
    Task SetManagerDisabledAsync(string companyId, bool disabled, CancellationToken ct = default);
    Task<string> GenerateNewPasswordAsync(
        string username, string companyId, string role, CancellationToken ct = default);
}

public interface IUserService
{
    Task<UserPermissionsResponseDto> ListPermissionsAsync(
        string companyId, CancellationToken ct = default);
    Task<(string Username, string GeneratedPassword, bool KeycloakProvisioned)> CreateUserAsync(
        string companyId, string username, string email, CancellationToken ct = default);
    Task UpdatePermissionsAsync(
        string companyId, string username, UpdatePermissionsDto dto, CancellationToken ct = default);
    Task<int> CreateRequestAsync(
        string companyId, string username, string kind, string newUsername,
        CancellationToken ct = default);
    Task<IReadOnlyList<CredentialRequestDto>> ListRequestsAsync(CancellationToken ct = default);
    Task<string> ResolveRequestAsync(int id, bool approve, CancellationToken ct = default);
}

public interface ISettingsService
{
    Task<SettingsDto> GetAsync(string companyId, CancellationToken ct = default);
    Task<UpdateSettingsResponseDto> UpdateAsync(UpdateSettingsDto dto, CancellationToken ct = default);
}

public interface IPriceService
{
    Task<LookupResponseDto> LookupByCodeAsync(string mode, string code, CancellationToken ct = default);
    Task<(int Added, int Assigned, int Total)> SeedPriceCatalogAsync(
        string companyId, CancellationToken ct = default);
    Task<PriceAnalysisResponseDto> GetPriceAnalysisAsync(
        string companyId, CancellationToken ct = default);
    Task<IReadOnlyList<PriceCorrectionResultDto>> ApplyPriceCorrectionsAsync(
        IReadOnlyList<PriceCorrectionDto> corrections, CancellationToken ct = default);
}

public interface IReportService
{
    Task<ReportResponseDto> GetReportAdsAsync(
        string companyId, string report, string sort,
        int offset, int limit, CancellationToken ct = default);
    Task<ReportResponseDto> GetRepublishQueueAsync(
        string companyId, string sort, int offset, int limit, CancellationToken ct = default);
    Task<long> GetRepublishCountAsync(string companyId, CancellationToken ct = default);
    Task<RepublishResponseDto> RepublishAdsWithNewIdentityAsync(
        string companyId, IReadOnlyList<int> ids, CancellationToken ct = default);
}

public interface ISystemService
{
    IntegrationDto GetIntegration();
    Task<StatusResponseDto> GetStatusAsync(CancellationToken ct = default);
    Task<CountsDto> GetCountsAsync(CancellationToken ct = default);
    Task<(int Companies, int Users, int Ads)> SeedPlatformAsync(CancellationToken ct = default);
}
