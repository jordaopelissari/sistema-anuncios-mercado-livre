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

/// <summary>
/// The single Mercado Livre integration contract. Two implementations:
/// local/mock (MercadoLivre:UseLocalIntegration = true, the default —
/// seed-backed data in the same shapes the real API returns) and the
/// real API client (false). Services and controllers only see this
/// interface; switching is configuration, never a rewrite.
/// Note: the real API does NOT deliver competitor prices or a median —
/// catalog dispute (price_to_win) and own-ad metrics are the signals.
/// </summary>
public interface IMercadoLivreIntegrationService
{
    bool IsLocal { get; }
    /// <summary>Searches catalog sheets by text (new-product registration),
    /// one page at a time. The query must contain a word with 3+ characters;
    /// an empty/short search is refused instead of returning everything.</summary>
    Task<CatalogSheetSearchResultDto> SearchCatalogSheetsAsync(
        string companyId, string query, int offset, int limit,
        CancellationToken ct = default);
    /// <summary>Buy-box competition state of one catalog ad.</summary>
    Task<CompetitionDto> GetCompetitionAsync(
        SyncAdRow ad, CancellationToken ct = default);
    /// <summary>Own-ad metrics (visits, sales) collected by the sync job.</summary>
    Task<(int Visits, int SalesCount)> GetAdMetricsAsync(
        SyncAdRow ad, CancellationToken ct = default);
    /// <summary>Buyer questions received by the company (sync job).</summary>
    Task<IReadOnlyList<QuestionRow>> FetchQuestionsAsync(
        string companyId, IReadOnlyList<SyncAdRow> ads,
        CancellationToken ct = default);
    /// <summary>Sends an answer the user approved (never automatic).</summary>
    Task AnswerQuestionAsync(
        string companyId, string mlQuestionId, string answerText,
        CancellationToken ct = default);
    /// <summary>ML price suggestion for one ad, when it exists.</summary>
    Task<decimal?> GetPriceSuggestionAsync(
        SyncAdRow ad, CancellationToken ct = default);
    /// <summary>Publishes a new ad or updates the existing ML listing
    /// (price/stock/title; description in a separate call, as the API
    /// requires). Caller validated price &gt; 0 and stock &gt;= 1.</summary>
    Task<PublishResult> PublishAdAsync(Ad ad, CancellationToken ct = default);
    /// <summary>Pauses the ML listing (status = paused).</summary>
    Task<PublishResult> PauseAdAsync(
        string companyId, string mlId, CancellationToken ct = default);
    /// <summary>Ids of every listing of the connected seller
    /// (scan/scroll past the offset ceiling).</summary>
    Task<IReadOnlyList<string>> ListSellerItemIdsAsync(
        string companyId, CancellationToken ct = default);
    /// <summary>Multiget of up to 20 listings, as snapshots to upsert.</summary>
    Task<IReadOnlyList<MlItemSnapshot>> GetItemsAsync(
        string companyId, IReadOnlyList<string> mlIds,
        CancellationToken ct = default);
    /// <summary>One listing by id (webhook items topic), or null when
    /// the ML no longer returns it.</summary>
    Task<MlItemSnapshot?> GetItemAsync(
        string companyId, string mlId, CancellationToken ct = default);
    /// <summary>One buyer question by id (webhook questions topic).</summary>
    Task<MlQuestionSnapshot?> GetQuestionAsync(
        string companyId, string mlQuestionId,
        CancellationToken ct = default);
}

/// <summary>One ML listing as the import/sync upsert consumes it.
/// Stage already translated to the panel funnel
/// (publicado | pausado | finalizado).</summary>
public record MlItemSnapshot(
    string MlId, string Title, decimal Price, int Stock, string Sku,
    string Condition, string CatalogProductId, bool CatalogListing,
    string Stage, int SoldQuantity, DateTime? PublishedAt);

/// <summary>One ML buyer question (webhook/polling share the shape).</summary>
public record MlQuestionSnapshot(
    string MlQuestionId, string MlItemId, string BuyerUsername,
    string QuestionText, string Status, DateTime CreatedAt);

/// <summary>
/// Store connection (OAuth), initial import and webhook intake/
/// processing. The seller token lives only in the backend, encrypted
/// at rest; the front receives status and the authorization URL only.
/// </summary>
public interface IMercadoLivreConnectionService
{
    Task<MlConnectionStatusDto> GetStatusAsync(
        string companyId, CancellationToken ct = default);
    /// <summary>Builds the ML authorization URL with a signed state
    /// (company_id + nonce + expiry, HMAC). Caller already checked the
    /// super-user + connect release.</summary>
    string BuildAuthorizationUrl(string companyId, string username);
    /// <summary>OAuth callback: validates the state, exchanges the code,
    /// reads /users/me, stores the encrypted refresh token and starts
    /// the initial import. Returns the company that connected.</summary>
    Task<string> HandleCallbackAsync(
        string code, string state, CancellationToken ct = default);
    Task DisconnectAsync(string companyId, CancellationToken ct = default);
    /// <summary>Starts an import run in the background; the status is
    /// read back through GetStatusAsync (LatestImport).</summary>
    Task<MlImportStatusDto> StartImportAsync(
        string companyId, CancellationToken ct = default);
    Task RunImportAsync(
        string companyId, int jobId, CancellationToken ct = default);
    /// <summary>Webhook intake: deduplicates and stores; returns fast.
    /// The payload is the raw JSON the ML sent.</summary>
    Task ReceiveWebhookAsync(string payload, CancellationToken ct = default);
    /// <summary>Processes due webhook events, each company isolated:
    /// one store failing never blocks the others.</summary>
    Task ProcessWebhookEventsAsync(CancellationToken ct = default);
    /// <summary>True when the company has a usable connection (real
    /// mode). In local mode always false — the mock needs no store.</summary>
    Task<bool> IsConnectedAsync(
        string companyId, CancellationToken ct = default);
}

/// <summary>Buyer questions: inbox, answer with history, AI suggestion
/// (suggestion only — a human always approves and sends).</summary>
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

/// <summary>Per-user UI preferences (e.g. catalog popup dismissed).</summary>
public interface IUserPreferenceService
{
    Task<string> GetAsync(
        string companyId, string username, string key,
        CancellationToken ct = default);
    Task SetAsync(
        string companyId, string username, string key, string value,
        CancellationToken ct = default);
}

/// <summary>Collects visits, questions and competition through the
/// integration and refreshes price diagnostics. Runs on a schedule
/// (MercadoLivre:SyncIntervalMinutes) against mock or real API alike.</summary>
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
    /// <summary>Platform admin changes a store's plan: the super
    /// user's permission set is reapplied and the cascade drops
    /// whatever the other users held above the new plan.</summary>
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
    /// <summary>The two redesigned queues: catalog dispute and own-ad
    /// price review, each item with its written diagnosis.</summary>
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


/// <summary>
/// Payment verification for the public signup — THE hook where the
/// real checkout plugs in later. Contract: given the e-mail and the
/// chosen plan, answer whether it is paid and which e-mail the payment
/// is registered to; the signup creates the store only for that
/// e-mail, so the flow does not change when payment becomes real.
/// Today's implementation always answers paid (Jordao, 2026-12-17:
/// "sempre vamos entender como que já foi pago por enquanto").
/// </summary>
public interface IPaymentVerificationService
{
    Task<PaymentVerificationDto> VerifyAsync(
        string email, string plan, CancellationToken ct = default);
}

/// <summary>Cloudflare Turnstile check for the public endpoints.
/// Disabled (always passes) when no secret key is configured, so dev
/// without keys keeps working; with a secret, a missing/invalid token
/// fails closed. The token is single-use: validate it once, on the
/// consequential call (creating the store), not on every step.</summary>
public interface ITurnstileValidator
{
    bool Enabled { get; }
    Task<bool> ValidateAsync(
        string token, string remoteIp, CancellationToken ct = default);
}

/// <summary>Public signup: payment check, then store + main user with
/// the plan's permission set and the chosen connection method.</summary>
public interface ISignupService
{
    SignupOptionsDto GetOptions();
    Task<PaymentVerificationDto> VerifyPaymentAsync(
        string email, string plan, CancellationToken ct = default);
    Task<SignupResponseDto> SignupAsync(
        SignupRequestDto dto, CancellationToken ct = default);
}
