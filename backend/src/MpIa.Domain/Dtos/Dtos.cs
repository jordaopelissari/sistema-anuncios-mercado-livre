using System.Text.Json.Serialization;

namespace MpIa.Domain;

// ─────────────────────────────────────────────────────────────────────────────
// DTOs — everything that crosses the API. NO entity leaves the service
// layer: AutoMapper (MpIa.Service/Mapping/MappingProfile.cs) converts
// entity → DTO and the controller only receives/returns DTOs.
// Global snake_case serialization (e.g.: photo_key, template_outdated)
// is configured in the Api's Program.cs — property names here follow C#
// (PascalCase). Where the JSON contract with the front still uses an old
// (Portuguese) field name, JsonPropertyName pins it: the rename is
// internal, the JSON the front sees does not change.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>An ad in the shape the front expects (the old `adShape`).</summary>
public record AdDto(
    int Id,
    string Title,
    string PhotoKey,
    decimal? Price,
    int? Stock,
    string Sku,
    string Barcode,
    string PartNumber,
    string OemCode,
    string MlId,
    string Stage,
    string Notes,
    int? TemplateVersion,
    bool? TemplateEnabled,
    bool TemplateOutdated,
    DateTime? TemplateRepublishedAt,
    decimal? MarketPrice,
    string MlSyncStatus,
    string MlSyncMessage,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string Condition,
    string CatalogProductId,
    bool CatalogListing,
    int Visits,
    int SalesCount);

/// <summary>Editable fields of an ad (create/update). Only the fields
/// actually sent are applied — the rest keep their current value.</summary>
public class AdUpsertDto
{
    public string CompanyId { get; set; } = "";
    public string Title { get; set; } = "";
    public string PhotoKey { get; set; } = "";
    public decimal? Price { get; set; }
    public int? Stock { get; set; }
    public string Sku { get; set; } = "";
    public string Barcode { get; set; } = "";
    public string PartNumber { get; set; } = "";
    public string OemCode { get; set; } = "";
    public string MlId { get; set; } = "";
    public string Stage { get; set; } = "";
    public string Notes { get; set; } = "";
    public string Condition { get; set; } = "";
    public string CatalogProductId { get; set; } = "";
    public bool? CatalogListing { get; set; }
    // Present in the JSON when the field was sent (even as null):
    // distinguishes "not sent" from "clear the field".
    public HashSet<string> SentFields { get; set; } = [];
}

public record ListAdsResponseDto(
    IReadOnlyList<AdDto> Ads,
    Dictionary<string, long> Counts,
    long Total,
    long FilteredTotal,
    int Offset,
    long Limit);

public record ReportResponseDto(IReadOnlyList<AdDto> Ads, long Total);

public record RepublishItemDto(int Id, bool Republished, string Message);

public record RepublishResponseDto(
    IReadOnlyList<RepublishItemDto> Results,
    int RepublishedCount,
    int TemplateVersion);

public record CompanyDto(
    string Id,
    string Name,
    string Tagline,
    string Theme,
    string Logo,
    string CustomLogoUrl,
    string ManagerUsername,
    string ManagerEmail,
    bool ManagerDisabled,
    bool Active,
    string InactiveReason,
    IReadOnlyList<string> Members,
    int UserCount,
    int UserLimit,
    double? MlRequestsPerSecondOverride,
    int? MlMaxConcurrentOverride,
    string Plan);

public record BannerDto(
    [property: JsonPropertyName("store_id")] string CompanyId,
    [property: JsonPropertyName("store_name")] string CompanyName,
    string Tagline,
    string Theme,
    string Logo,
    string CustomLogoUrl);

public class UpdateBannerDto
{
    [JsonPropertyName("store_name")]
    public string CompanyName { get; set; } = "";
    public string Tagline { get; set; } = "";
    public string Theme { get; set; } = "";
    public string Logo { get; set; } = "";
}

public class UploadLogoDto
{
    public string DataBase64 { get; set; } = "";
    public string MimeType { get; set; } = "";
}

public record SaveManagerResponseDto(
    bool Ok,
    string Username,
    string Email,
    bool Registered,
    [property: JsonPropertyName("senha_gerada")] string GeneratedPassword,
    bool KeycloakProvisioned);

public record UserPermissionsDto(
    string Username,
    string Email,
    bool CreateAds,
    bool PublishAds,
    bool ChangePrice,
    bool EditIdentity,
    bool EditBanner,
    bool EditMargin,
    bool EditPhotoLimit,
    bool EditAiThreshold,
    bool ValidatePrice,
    bool ViewReports,
    bool AnswerQuestions,
    bool UseAnswerSuggestion,
    bool ConnectMercadoLivre,
    bool UseBarcodeLookup,
    bool UseCatalogDispute,
    bool UseAiPhoto,
    string ConnectionMethod,
    string SecondFactor);

public record UserPermissionsResponseDto(
    IReadOnlyList<UserPermissionsDto> Users,
    int UserLimit,
    int TotalUsers);

public class UpdatePermissionsDto
{
    public bool? CreateAds { get; set; }
    public bool? PublishAds { get; set; }
    public bool? ChangePrice { get; set; }
    public bool? EditIdentity { get; set; }
    public bool? EditBanner { get; set; }
    public bool? EditMargin { get; set; }
    public bool? EditPhotoLimit { get; set; }
    public bool? EditAiThreshold { get; set; }
    public bool? ValidatePrice { get; set; }
    public bool? ViewReports { get; set; }
    public bool? AnswerQuestions { get; set; }
    public bool? UseAnswerSuggestion { get; set; }
    public bool? ConnectMercadoLivre { get; set; }
    public bool? UseBarcodeLookup { get; set; }
    public bool? UseCatalogDispute { get; set; }
    public bool? UseAiPhoto { get; set; }
}

/// <summary>Public signup (Assinar on the home): creates the store and
/// its main user with the chosen plan's permission set. The payment
/// check runs before creation (IPaymentVerificationService — today it
/// always answers paid; the real checkout plugs in there).</summary>
public class SignupRequestDto
{
    public string CompanyName { get; set; } = "";
    public string OwnerName { get; set; } = "";
    public string Email { get; set; } = "";
    /// <summary>Chosen password (password connection). Empty when the
    /// connection is Google SSO — no password is asked then.</summary>
    public string Password { get; set; } = "";
    /// <summary>basic | medium | complete</summary>
    public string Plan { get; set; } = "basic";
    /// <summary>google | password</summary>
    public string ConnectionMethod { get; set; } = "password";
    /// <summary>none | totp | passkey — never forced.</summary>
    public string SecondFactor { get; set; } = "none";
    /// <summary>Cloudflare Turnstile token from the signup widget.
    /// Required only when the backend has a Turnstile secret key
    /// configured (production); empty in dev without keys.</summary>
    public string TurnstileToken { get; set; } = "";
}

public record SignupResponseDto(
    bool Ok,
    string CompanyId,
    string CompanyName,
    string Username,
    string Email,
    string Plan,
    string ConnectionMethod,
    string SecondFactor,
    bool KeycloakProvisioned,
    bool GoogleSsoAvailable);

/// <summary>What the signup screen needs before rendering: whether the
/// Google SSO button can appear (credentials configured by environment).</summary>
public record SignupOptionsDto(bool GoogleSsoAvailable);

/// <summary>Payment verification answer: paid or not, and the e-mail
/// the payment was registered to — the signup only creates the store
/// for that e-mail. Today always paid (see the service).</summary>
public record PaymentVerificationDto(bool Paid, string Email, string Plan);

public record CredentialRequestDto(
    int Id,
    [property: JsonPropertyName("store_id")] string CompanyId,
    string Username,
    string Kind,
    string NewUsername,
    string Status,
    DateTime CreatedAt);

public record AdTemplateDto(bool Enabled, string Html, int Version);

public record PaginationDto(
    int PageSize,
    int PricePageSize,
    int ReportPageSize,
    int RepublishPageSize,
    int CatalogPageSize);

public record SettingsDto(
    [property: JsonPropertyName("cadastro_start_field")] string RegistrationStartField,
    string Appearance,
    AdTemplateDto AdTemplate,
    decimal SalesFeePercent,
    int PhotoLimitPerAd,
    int PhotoLimitMax,
    double AiConfidenceThreshold,
    PaginationDto Pagination,
    MlRateLimitsDto? MlRateLimits);

/// <summary>Mercado Livre API rate limits as saved by the platform
/// admin; null fields mean the appsettings default is in force. The
/// effective defaults ride along so the admin screen can show them.</summary>
public record MlRateLimitsDto(
    double? RequestsPerSecondPerCompany,
    int? MaxConcurrentPerCompany,
    int? MaxConcurrentRequests,
    double DefaultRequestsPerSecondPerCompany,
    int DefaultMaxConcurrentPerCompany,
    int DefaultMaxConcurrentRequests);

public class UpdateSettingsDto
{
    [JsonPropertyName("cadastro_start_field")]
    public string RegistrationStartField { get; set; } = "";
    public string Appearance { get; set; } = "";
    public int? PageSize { get; set; }
    public int? PricePageSize { get; set; }
    public int? ReportPageSize { get; set; }
    public int? RepublishPageSize { get; set; }
    public int? CatalogPageSize { get; set; }
    public decimal? SalesFeePercent { get; set; }
    public bool? AdTemplateEnabled { get; set; }
    public string AdTemplateHtml { get; set; } = "";
    [JsonPropertyName("store_id")]
    public string CompanyId { get; set; } = "";
    public int? PhotoLimitPerAd { get; set; }
    public int? PhotoLimitMax { get; set; }
    public double? AiConfidenceThreshold { get; set; }
    // Mercado Livre API rate limits (platform admin only; enforced in
    // the controller). Null clears back to the default.
    public double? MlRequestsPerSecondPerCompany { get; set; }
    public int? MlMaxConcurrentPerCompany { get; set; }
    public int? MlMaxConcurrentRequests { get; set; }
    public double? MlRequestsPerSecondOverride { get; set; }
    public int? MlMaxConcurrentOverride { get; set; }
    public HashSet<string> SentFields { get; set; } = [];
}

public record UpdateSettingsResponseDto(bool Ok, bool TemplateChanged, int TemplateVersion);

public record IntegrationDto(
    string ApiBaseUrl,
    string KeycloakUrl,
    bool RedisEnabled,
    string Mode);

public record StatusStepDto(string Key, string Label, string Status, string Detail);

public record StatusResponseDto(string Mode, IReadOnlyList<StatusStepDto> Steps);

public record CountsDto(
    [property: JsonPropertyName("lojas")] long Companies,
    [property: JsonPropertyName("usuarios")] long Users,
    [property: JsonPropertyName("credenciais")] long Credentials,
    [property: JsonPropertyName("anuncios")] long Ads,
    [property: JsonPropertyName("solicitacoes")] long Requests,
    [property: JsonPropertyName("catalogos")] long CatalogItems,
    [property: JsonPropertyName("arquivos")] long Files);

public record PriceAnalysisItemDto(
    int Id,
    string Title,
    string PhotoKey,
    string MlId,
    bool Active,
    decimal Price,
    decimal MarketPrice,
    decimal BandMin,
    decimal BandMax,
    int Comparables,
    decimal DeviationPct,
    string Status,
    string MlSyncStatus,
    string MlSyncMessage);

public record PriceAnalysisSummaryDto(
    int Total,
    int Wrong,
    int Above,
    int Below,
    int Ok,
    int CatalogTotal);

public record PriceAnalysisResponseDto(
    IReadOnlyList<PriceAnalysisItemDto> Items,
    PriceAnalysisSummaryDto Summary);

public record PriceCorrectionDto(int Id, decimal Price);

public record PriceCorrectionResultDto(int Id, bool MlUpdated, string Message);

public record CatalogProductDto(
    string Title,
    string Vehicle,
    string Years,
    string Side,
    string Condition,
    string PartNumber,
    string Oem,
    decimal Price,
    int Stock,
    string Sku,
    string Barcode,
    string PhotoKey);

public record LookupResponseDto(bool Found, CatalogProductDto? Product);

public record IdentifyResponseDto(
    [property: JsonPropertyName("titulo")] string Title,
    [property: JsonPropertyName("confianca")] double Confidence,
    [property: JsonPropertyName("precisa_segunda_opiniao")] bool NeedsSecondOpinion,
    string PartNumber,
    string Oem,
    [property: JsonPropertyName("observacao")] string Note);

public record MeDto(
    string Username,
    string Role,
    [property: JsonPropertyName("store_id")] string CompanyId,
    string Email);

public class LegacyLoginDto
{
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
}

public record LegacyLoginResponseDto(bool Ok, string Username, string Role, string Token);

// ── Mercado Livre integration MVP ────────────────────────────────────────────

/// <summary>A catalog sheet found by search: the standard title, photos
/// and specs every seller of that product shares. Publishing linked to
/// the sheet means the user only sets price, stock and shipping.</summary>
public record CatalogSheetDto(
    string CatalogProductId,
    string Title,
    string PhotoKey,
    string Condition,
    string PartNumber,
    string Oem,
    string Attributes,
    bool HasPriceDispute);

/// <summary>One page of catalog sheet search results. The search never
/// returns the whole catalog: offset/limit slice it and Total says how
/// many sheets matched, for the front pager.</summary>
public record CatalogSheetSearchResultDto(
    IReadOnlyList<CatalogSheetDto> Sheets,
    int Total,
    int Offset,
    int Limit);

/// <summary>Buy-box competition state of one catalog ad (price_to_win).</summary>
public record CompetitionDto(
    int AdId,
    string CatalogProductId,
    string Status,
    decimal? PriceToWin,
    decimal CurrentPrice,
    double VisitShare,
    int CompetitorsSharingFirstPlace,
    IReadOnlyList<string> Boosts,
    string WinnerSeller,
    decimal? WinnerPrice,
    DateTime ReadAt);

/// <summary>One item of a price queue, with the diagnosis written out.</summary>
public record PriceQueueItemDto(
    int Id,
    string Title,
    string PhotoKey,
    string MlId,
    string Condition,
    bool CatalogListing,
    decimal Price,
    string Severity,
    string Reason,
    decimal? SuggestedPrice,
    CompetitionDto? Competition,
    int DaysPublished,
    int Visits,
    int Questions,
    int SalesCount);

public record PriceQueuesResponseDto(
    IReadOnlyList<PriceQueueItemDto> CatalogQueue,
    IReadOnlyList<PriceQueueItemDto> ReviewQueue,
    bool LocalIntegration);

public record QuestionDto(
    int Id,
    int AdId,
    string AdTitle,
    string PhotoKey,
    string BuyerUsername,
    string QuestionText,
    string Status,
    DateTime CreatedAt,
    string AnswerText,
    string AnsweredBy,
    string AnswerSource,
    DateTime? AnsweredAt);

public record QuestionsResponseDto(
    IReadOnlyList<QuestionDto> Questions,
    long Total,
    long PendingTotal);

public class AnswerQuestionDto
{
    public string CompanyId { get; set; } = "";
    public string AnswerText { get; set; } = "";
    /// <summary>manual | ai_suggestion</summary>
    public string Source { get; set; } = "manual";
}

/// <summary>AI answer suggestion. It is NEVER sent automatically: the
/// user reads, edits and approves. Confidence and kind tell the screen
/// how much to trust it (negotiation/condition questions are human-only).</summary>
public record AnswerSuggestionDto(
    string SuggestedText,
    double Confidence,
    string Kind,
    bool HumanOnly,
    string Note);

public record UserPreferenceDto(string Key, string Value);

/// <summary>Store connection state shown in the panel. Never carries a
/// token: nickname/status/dates only.</summary>
public record MlConnectionStatusDto(
    bool LocalIntegration,
    bool Connected,
    string Status,
    string Nickname,
    long MlUserId,
    string ConnectedBy,
    DateTime? ConnectedAt,
    DateTime? LastSyncAt,
    string LastError,
    MlImportStatusDto? LatestImport);

public record MlImportStatusDto(
    int Id,
    string Status,
    int TotalItems,
    int ImportedItems,
    string Message,
    DateTime StartedAt,
    DateTime? FinishedAt);

/// <summary>Start of the OAuth flow: the front only redirects the
/// browser to AuthorizationUrl (Mercado Livre login/consent page).</summary>
public record MlConnectStartDto(string AuthorizationUrl);
