namespace MpIa.Domain;

public record PublishResult(bool Updated, string MlId, string Message);

public record IdentificationResult(
    string Title, double Confidence, bool NeedsSecondOpinion,
    string PartNumber, string Oem, string Note);

public interface IMercadoLibreService
{

    Task<PublishResult> PublishAsync(string title, decimal? price);

    Task<(decimal Market, int Comparables)> ComparePriceAsync(int adId, decimal currentPrice, decimal? savedMarketPrice);
}

public interface IMercadoLivreIntegrationService
{
    bool IsLocal { get; }

    Task<CatalogSheetSearchResultDto> SearchCatalogSheetsAsync(
        string companyId, string query, int offset, int limit,
        CancellationToken ct = default);

    Task<CompetitionDto> GetCompetitionAsync(
        SyncAdRow ad, CancellationToken ct = default);

    Task<(int Visits, int SalesCount)> GetAdMetricsAsync(
        SyncAdRow ad, CancellationToken ct = default);

    Task<IReadOnlyList<QuestionRow>> FetchQuestionsAsync(
        string companyId, IReadOnlyList<SyncAdRow> ads,
        CancellationToken ct = default);

    Task AnswerQuestionAsync(
        string companyId, string mlQuestionId, string answerText,
        CancellationToken ct = default);

    Task<decimal?> GetPriceSuggestionAsync(
        SyncAdRow ad, CancellationToken ct = default);

    Task<PublishResult> PublishAdAsync(Ad ad, CancellationToken ct = default);

    Task<PublishResult> PauseAdAsync(
        string companyId, string mlId, CancellationToken ct = default);

    Task<IReadOnlyList<string>> ListSellerItemIdsAsync(
        string companyId, CancellationToken ct = default);

    Task<IReadOnlyList<MlItemSnapshot>> GetItemsAsync(
        string companyId, IReadOnlyList<string> mlIds,
        CancellationToken ct = default);

    Task<MlItemSnapshot?> GetItemAsync(
        string companyId, string mlId, CancellationToken ct = default);

    Task<MlQuestionSnapshot?> GetQuestionAsync(
        string companyId, string mlQuestionId,
        CancellationToken ct = default);
}

public record MlItemSnapshot(
    string MlId, string Title, decimal Price, int Stock, string Sku,
    string Condition, string CatalogProductId, bool CatalogListing,
    string Stage, int SoldQuantity, DateTime? PublishedAt);

public record MlQuestionSnapshot(
    string MlQuestionId, string MlItemId, string BuyerUsername,
    string QuestionText, string Status, DateTime CreatedAt);

public interface IMercadoLivreConnectionService
{
    Task<MlConnectionStatusDto> GetStatusAsync(
        string companyId, CancellationToken ct = default);

    string BuildAuthorizationUrl(string companyId, string username);

    Task<string> HandleCallbackAsync(
        string code, string state, CancellationToken ct = default);
    Task DisconnectAsync(string companyId, CancellationToken ct = default);

    Task<MlImportStatusDto> StartImportAsync(
        string companyId, CancellationToken ct = default);
    Task RunImportAsync(
        string companyId, int jobId, CancellationToken ct = default);

    Task ReceiveWebhookAsync(string payload, CancellationToken ct = default);

    Task ProcessWebhookEventsAsync(CancellationToken ct = default);

    Task<bool> IsConnectedAsync(
        string companyId, CancellationToken ct = default);
}

public interface IQuestionService
{
    Task<QuestionsResponseDto> ListAsync(
        string companyId, string status, int offset, int limit,
        CancellationToken ct = default);
    Task<IReadOnlyList<QuestionDto>> HistoryAsync(
        string companyId, int adId, string buyerUsername,
        CancellationToken ct = default);
    Task<QuestionDto> AnswerAsync(
        int questionId, string username, AnswerQuestionDto dto,
        CancellationToken ct = default);
    Task<AnswerSuggestionDto> SuggestAnswerAsync(
        int questionId, CancellationToken ct = default);
}

public interface IUserPreferenceService
{
    Task<string> GetAsync(
        string companyId, string username, string key,
        CancellationToken ct = default);
    Task SetAsync(
        string companyId, string username, string key, string value,
        CancellationToken ct = default);
}

public interface IMercadoLivreSyncService
{
    Task SyncAllCompaniesAsync(CancellationToken ct = default);
    Task SyncCompanyAsync(string companyId, CancellationToken ct = default);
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

    Task SetPlanAsync(string companyId, string plan, CancellationToken ct = default);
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

    Task<PriceQueuesResponseDto> GetPriceQueuesAsync(
        string companyId, CancellationToken ct = default);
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

public interface IPaymentVerificationService
{
    Task<PaymentVerificationDto> VerifyAsync(
        string email, string plan, CancellationToken ct = default);
}

public interface ITurnstileValidator
{
    bool Enabled { get; }
    Task<bool> ValidateAsync(
        string token, string remoteIp, CancellationToken ct = default);
}

public interface ISignupService
{
    SignupOptionsDto GetOptions();
    Task<PaymentVerificationDto> VerifyPaymentAsync(
        string email, string plan, CancellationToken ct = default);
    Task<SignupResponseDto> SignupAsync(
        SignupRequestDto dto, CancellationToken ct = default);
}
