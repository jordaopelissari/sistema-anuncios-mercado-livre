namespace MpIa.Domain;

// ─────────────────────────────────────────────────────────────────────────────
// Entities. Multi-company: almost everything belongs to a Company — ads,
// users, permissions and credentials are PER COMPANY. One company never
// sees another's data: every query filters by CompanyId.
//
// These classes are the DOMAIN: they know nothing about the database
// (no Dapper/EF), HTTP or JSON. What crosses the API are DTOs
// (MpIa.Domain/Dtos), converted by AutoMapper — no entity leaves the
// service layer.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>A company on the platform (e.g.: União, Istranhu, Veste Bem).</summary>
public class Company
{
    public string Id { get; set; } = "";                 // "uniao", "istranhu"...
    public string Name { get; set; } = "";
    public string Tagline { get; set; } = "";
    public string Theme { get; set; } = "preto";          // preto | amarelo | branco
    public string Logo { get; set; } = "exemplo";        // exemplo | personalizado | sem-logo
    public string CustomLogoKey { get; set; } = "";      // file key in the file store

    // The company's CONTROL super user (who grants functions inside it).
    public string SuperUserUsername { get; set; } = "";
    public string SuperUserEmail { get; set; } = "";
    public bool SuperUserDisabled { get; set; }

    /// <summary>Subscription plan: basic | medium | complete. The plan
    /// is the ceiling of the super user's permission set (DomainRules).</summary>
    public string Plan { get; set; } = "complete";

    public bool Active { get; set; } = true;
    public string InactiveReason { get; set; } = "";

    // Company limits (granted by the platform admin to the super user).
    public int PhotosPerAdLimit { get; set; } = 50;
    public int MaxPhotosLimit { get; set; } = 50;     // ceiling given by the admin
    public double AiConfidenceIndex { get; set; } = 0.65;

    // Mercado Livre API rate-limit override for this company only,
    // set by the platform admin. Null = platform default applies.
    public double? MlRequestsPerSecondOverride { get; set; }
    public int? MlMaxConcurrentOverride { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Usernames registered in the company. Not a table column: comes from
    /// the sp_companies_list function (array_agg over user_permissions).
    /// sp_company_get does not return it, so it stays empty there.
    /// </summary>
    public string[] Members { get; set; } = [];
}

/// <summary>An ad/product of a company, at some stage of the funnel.</summary>
public class Ad
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public string Title { get; set; } = "";
    public string PhotoKey { get; set; } = "";
    public decimal? Price { get; set; }
    public int? Stock { get; set; }
    public string Sku { get; set; } = "";
    public string Barcode { get; set; } = "";
    public string PartNumber { get; set; } = "";
    public string OemCode { get; set; } = "";

    /// <summary>MLB number once published (publishing itself is simulated in the MVP).</summary>
    public string MlId { get; set; } = "";
    /// <summary>fotos | cadastro | revisao | publicado | pausado | finalizado</summary>
    public string Stage { get; set; } = "fotos";
    public string Notes { get; set; } = "";

    // Visual-identity state AT publish time — compared with the current
    // state so the backend can say whether the ad went stale.
    public int? TemplateVersion { get; set; }
    public bool? TemplateActive { get; set; }

    /// <summary>When the ad was republished with the then-current identity,
    /// via bulk republish: the record that the republish happened — the
    /// stamps move to the current version/state and this instant stays as
    /// proof, shown on the card. Null on ads never republished that way.</summary>
    public DateTime? TemplateRepublishedAt { get; set; }

    /// <summary>Market price (ML comparables) for price analysis.</summary>
    public decimal? MarketPrice { get; set; }
    /// <summary>sincronizado | falhou | empty (simulated publish return).</summary>
    public string MlSyncStatus { get; set; } = "";
    public string MlSyncMessage { get; set; } = "";

    /// <summary>novo | usado. Used ads never enter a catalog page, so
    /// they have no buy-box dispute — only own-ad diagnosis.</summary>
    public string Condition { get; set; } = "novo";
    /// <summary>Catalog sheet id when the ad is linked to one ("" = none).</summary>
    public string CatalogProductId { get; set; } = "";
    public bool CatalogListing { get; set; }
    /// <summary>Own-ad metrics collected by the sync job (visits/sales).</summary>
    public int Visits { get; set; }
    public int SalesCount { get; set; }
    public DateTime? PublishedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Validated by the DATABASE (template_outdated column of the
    /// sp_ads_* functions): not a table column. True when a live
    /// publication (publicado/pausado) went out with an identity
    /// (version or toggle) different from the current one.
    /// </summary>
    public bool TemplateOutdated { get; set; }
}

/// <summary>
/// The permission flags of ONE user inside ONE company.
/// The platform admin has everything; the company's super user only grants
/// to others what they have themselves.
/// </summary>
public class UserPermission
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public string Username { get; set; } = "";
    public string Email { get; set; } = "";

    public bool CanCreateAds { get; set; }
    public bool CanPublishAds { get; set; }
    public bool CanChangePrice { get; set; }
    public bool CanEditIdentity { get; set; }
    public bool CanEditBanner { get; set; }
    public bool CanEditMargin { get; set; }
    public bool CanEditPhotoLimit { get; set; }
    public bool CanEditAiIndex { get; set; }
    public bool CanValidatePrice { get; set; }
    public bool CanViewReports { get; set; }
    public bool CanAnswerQuestions { get; set; }
    public bool CanUseAnswerSuggestion { get; set; }
    /// <summary>Connect/disconnect the store's Mercado Livre account
    /// (OAuth). Only the company's super user uses it in practice, and
    /// only when the platform admin released it to them.</summary>
    public bool CanConnectMercadoLivre { get; set; }
    /// <summary>Register by barcode/EAN lookup (medium plan and up).</summary>
    public bool CanUseBarcodeLookup { get; set; }
    /// <summary>Catalog dispute / buy box: catalog-sheet registration
    /// and the dispute queue (medium plan and up).</summary>
    public bool CanUseCatalogDispute { get; set; }
    /// <summary>Register by photo with AI identification (complete
    /// plan only — every AI function is born in the complete plan).</summary>
    public bool CanUseAiPhoto { get; set; }
    /// <summary>How this user connects: google (SSO) | password.</summary>
    public string ConnectionMethod { get; set; } = "password";
    /// <summary>Chosen second factor: none | totp | passkey. Nobody is
    /// forced into one to subscribe.</summary>
    public string SecondFactor { get; set; } = "none";

    public DateTime? UpdatedAt { get; set; }
}

/// <summary>
/// A person's login credential: stores ONLY the password hash.
/// The platform admin has CompanyId = "" (the database NULL becomes ''
/// via COALESCE in sp_credential_get). Generating a new password swaps
/// the hash on the spot (the old password dies) — the plain-text password
/// shows up only ONCE, in the response of the operation that generated it.
/// The MAIN login is Keycloak (realm MP-IA); this table is the panel's
/// user base and the legacy fallback, switched off by default.
/// </summary>
public class Credential
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string CompanyId { get; set; } = "";
    public string Role { get; set; } = "comum";         // admin | comum
    public string PasswordHash { get; set; } = "";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Password/login change request that the admin approves or rejects.</summary>
public class CredentialRequest
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public string Username { get; set; } = "";
    public string Type { get; set; } = "senha";          // senha | login
    public string NewUsername { get; set; } = "";
    public string Status { get; set; } = "aguardando_aprovacao"; // aguardando_aprovacao | concluida | recusada
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Platform-wide settings (single row, Id = 1).</summary>
public class Settings
{
    public int Id { get; set; } = 1;
    public string InitialRegistrationField { get; set; } = "fotos"; // fotos | codigo_barras | sku
    public string Appearance { get; set; } = "preto";            // preto (padrao) | branco

    // Visual identity: ONE HTML template with {{descricao}} in the middle.
    public bool TemplateActive { get; set; } = true;
    public string TemplateHtml { get; set; } = "";
    public int TemplateVersion { get; set; } = 1;

    /// <summary>Sale fee % for the sales report (Mercado Pago/margin).</summary>
    public decimal SaleFeePercent { get; set; } = 17m;

    /// <summary>Items per page of the panel card list: 10, 20 or 50.</summary>
    public int ItemsPerPage { get; set; } = 10;

    /// <summary>Items per page of the Price analysis list: 5, 10 or 15.</summary>
    public int ItemsPerPagePrices { get; set; } = 10;

    /// <summary>Items per page of the Reports list: 10, 20 or 50.</summary>
    public int ItemsPerPageReports { get; set; } = 10;

    /// <summary>Items per page of the republish queue: 10, 20 or 50.</summary>
    public int ItemsPerPageRepublish { get; set; } = 10;

    /// <summary>Items per page of the catalog sheet search: 5, 10 or 15.</summary>
    public int ItemsPerPageCatalog { get; set; } = 5;

    /// <summary>Mercado Livre API rate limits set by the platform
    /// admin. Null = the appsettings default applies.</summary>
    public double? MlRequestsPerSecondPerCompany { get; set; }
    public int? MlMaxConcurrentPerCompany { get; set; }
    public int? MlMaxConcurrentRequests { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Item of the lookup base by SKU/barcode (simple lookup).</summary>
public class CatalogItem
{
    public int Id { get; set; }
    public string Sku { get; set; } = "";
    public string Barcode { get; set; } = "";
    public string Title { get; set; } = "";
    public string Vehicle { get; set; } = "";
    public string Years { get; set; } = "";
    public string Side { get; set; } = "";
    public string Condition { get; set; } = "";
    public string PartNumber { get; set; } = "";
    public string Oem { get; set; } = "";
    public decimal Price { get; set; }
    public int Stock { get; set; }
    public string PhotoKey { get; set; } = "";
}

/// <summary>File the BACKEND sends to the front, base64 in the database:
/// the banner's custom logo (logos/...), the companies' default logos
/// (logos-padrao/...) and the ads' EXAMPLE PHOTOS (fotos/&lt;photo_key&gt;).
/// No binary photo or file in the repo: the base64 lives in seed.sql and
/// the API serves each file at GET /api/files/{key} with the row's MimeType.</summary>
public class StoredFile
{
    public string Key { get; set; } = "";                // e.g.: "logos/uniao.png"
    public string MimeType { get; set; } = "application/octet-stream";
    public string ContentBase64 { get; set; } = "";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Domain rules that depend on neither the database nor HTTP.</summary>
public static class DomainRules
{
    public static readonly string[] AllStages =
        ["fotos", "cadastro", "revisao", "publicado", "pausado", "finalizado"];

    /// <summary>
    /// A live publication (publicado/pausado) has a stale identity when
    /// the identity it went out with — version or toggle — differs from
    /// the current one. Old null stamps count as version 1 with the HTML
    /// on (the identity's default state when those ads were published).
    /// The same rule lives in SQL (procedures.sql) — the database is the
    /// authority; this is the C# mirror for in-memory/test use.
    /// </summary>
    public static bool IsIdentityOutdated(Ad ad, Settings currentSettings)
    {
        if (ad.Stage is not ("publicado" or "pausado")) return false;
        return (ad.TemplateVersion ?? 1) != currentSettings.TemplateVersion
            || (ad.TemplateActive ?? true) != currentSettings.TemplateActive;
    }

    // ── Subscription plans (Jordao, 2026-12-17) ──────────────────────────
    // The plan is a permission SET: the super user is born with exactly
    // the plan's set and only grants inside it (cascade). Basic:
    // register ads and pull/import them simply. Medium adds the
    // catalog dispute (buy box) and barcode/EAN registration. Complete
    // adds everything AI: photo registration, answer suggestion — a
    // future AI function is born in the complete plan only.
    public const string PlanBasic = "basic";
    public const string PlanMedium = "medium";
    public const string PlanComplete = "complete";

    public static bool IsValidPlan(string plan) =>
        plan is PlanBasic or PlanMedium or PlanComplete;

    /// <summary>Ready-made permission sets (single source — no loose flag in code).</summary>
    public static void GrantAllPermissions(UserPermission user) =>
        GrantPlanPermissions(user, PlanComplete);

    /// <summary>Applies exactly the plan's permission set (true inside
    /// the plan, false above it) — used at signup, when the platform
    /// admin changes a store's plan, and as the ceiling check.</summary>
    public static void GrantPlanPermissions(UserPermission user, string plan)
    {
        var medium = plan is PlanMedium or PlanComplete;
        var complete = plan is PlanComplete;
        // Basic: register + publish + import/pull, prices, banner,
        // reports and answering buyers by hand.
        user.CanCreateAds = user.CanPublishAds = user.CanChangePrice =
        user.CanEditBanner = user.CanViewReports =
        user.CanAnswerQuestions = user.CanConnectMercadoLivre = true;
        // Medium: catalog dispute/buy box, barcode/EAN, identity, margin.
        user.CanValidatePrice = user.CanUseBarcodeLookup =
        user.CanUseCatalogDispute = user.CanEditIdentity =
        user.CanEditMargin = medium;
        // Complete: everything AI (photo, answer suggestion, AI index)
        // and the photo limit.
        user.CanUseAiPhoto = user.CanUseAnswerSuggestion =
        user.CanEditAiIndex = user.CanEditPhotoLimit = complete;
        user.UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>True when the permission is inside the plan's set —
    /// the ceiling nobody grants above.</summary>
    public static bool PlanAllows(string plan, Func<UserPermission, bool> flag)
    {
        var probe = new UserPermission();
        GrantPlanPermissions(probe, plan);
        return flag(probe);
    }

    /// <summary>New users start with no EDIT permission — seeing the
    /// ads belongs to everyone, it is not a permission; the super user
    /// grants the rest.</summary>
    public static void GrantDefaultPermissionsForNewUser(UserPermission user)
    {
        user.CanCreateAds = user.CanPublishAds = user.CanChangePrice = user.CanEditIdentity =
        user.CanEditBanner = user.CanEditMargin = user.CanEditPhotoLimit = user.CanEditAiIndex =
        user.CanValidatePrice = user.CanViewReports =
        user.CanAnswerQuestions = user.CanUseAnswerSuggestion =
        user.CanConnectMercadoLivre = user.CanUseBarcodeLookup =
        user.CanUseCatalogDispute = user.CanUseAiPhoto = false;
        user.UpdatedAt = DateTime.UtcNow;
    }
}

/// <summary>A buyer question on one ad (Mercado Livre Q&amp;A).</summary>
public class AdQuestion
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public int AdId { get; set; }
    public string MlQuestionId { get; set; } = "";
    public string BuyerUsername { get; set; } = "";
    public string QuestionText { get; set; } = "";
    /// <summary>pending | answered</summary>
    public string Status { get; set; } = "pending";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>One answer sent to a buyer question. Answers are public on
/// Mercado Livre and cannot be edited after sending — the AI only ever
/// suggests; a human approves and sends.</summary>
public class AdQuestionAnswer
{
    public int Id { get; set; }
    public int QuestionId { get; set; }
    public string AnswerText { get; set; } = "";
    public string AnsweredBy { get; set; } = "";
    /// <summary>manual | ai_suggestion (suggested, human-approved)</summary>
    public string Source { get; set; } = "manual";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>One price_to_win reading of a catalog ad, taken by the sync
/// job. The history shows the buy-box dispute moving over time.</summary>
public class CompetitionReading
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public int AdId { get; set; }
    public string CatalogProductId { get; set; } = "";
    /// <summary>winning | competing | sharing_first_place | listed</summary>
    public string Status { get; set; } = "listed";
    public decimal? PriceToWin { get; set; }
    public decimal CurrentPrice { get; set; }
    public double VisitShare { get; set; }
    public int CompetitorsSharingFirstPlace { get; set; }
    /// <summary>Missing boosts, comma-separated (e.g. "frete_gratis,full").</summary>
    public string Boosts { get; set; } = "";
    public string WinnerSeller { get; set; } = "";
    public decimal? WinnerPrice { get; set; }
    public DateTime ReadAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Latest price diagnosis of one ad, refreshed by the sync job.
/// Kind catalog = buy-box dispute; kind review = own-ad diagnosis
/// (days published, visits, questions, sales) for used/standalone ads.
/// Reason is written for the user to read, never a bare number.</summary>
public class PriceDiagnostic
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public int AdId { get; set; }
    public string Kind { get; set; } = "review";
    /// <summary>ok | attention | high</summary>
    public string Severity { get; set; } = "ok";
    public string Reason { get; set; } = "";
    public decimal? SuggestedPrice { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Per-user UI preference (e.g. catalog-dispute popup dismissed).</summary>
public class UserPreference
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public string Username { get; set; } = "";
    public string PreferenceKey { get; set; } = "";
    public string PreferenceValue { get; set; } = "";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// The company's Mercado Livre connection: ONE per company, ONE
/// ml_user_id per company (both unique in the database). The refresh
/// token is stored ONLY encrypted (AES-GCM, key from the environment);
/// the access token is never persisted and no token ever reaches the
/// front. Status: connected | needs_reconnect (invalid_grant / revoked)
/// | error.
/// </summary>
public class MlConnection
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public long MlUserId { get; set; }
    public string Nickname { get; set; } = "";
    public string Scopes { get; set; } = "";
    public string Status { get; set; } = "connected";
    public string RefreshTokenEncrypted { get; set; } = "";
    public string ConnectedBy { get; set; } = "";
    public DateTime ConnectedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastSyncAt { get; set; }
    public string LastError { get; set; } = "";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>One webhook notification received from Mercado Livre.
/// The receiver only stores it (deduplicated by EventId) and answers
/// 200 fast; a worker processes it asynchronously, routed by MlUserId
/// to the company. Status: pending | processing | done | dead.</summary>
public class MlWebhookEvent
{
    public long Id { get; set; }
    public string EventId { get; set; } = "";
    public string Topic { get; set; } = "";
    public string Resource { get; set; } = "";
    public long? MlUserId { get; set; }
    public string CompanyId { get; set; } = "";
    public string Payload { get; set; } = "";
    public string Status { get; set; } = "pending";
    public int Attempts { get; set; }
    public string LastError { get; set; } = "";
    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;
    public DateTime NextAttemptAt { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessedAt { get; set; }
}

/// <summary>One import run of the store's existing ads (initial import
/// on connect, or a manual "import now"). Status: running | done | error.</summary>
public class MlImportJob
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public string Status { get; set; } = "running";
    public int TotalItems { get; set; }
    public int ImportedItems { get; set; }
    public string Message { get; set; } = "";
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? FinishedAt { get; set; }
}
