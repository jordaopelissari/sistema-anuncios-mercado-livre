namespace MpIa.Domain;

public class Company
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Tagline { get; set; } = "";
    public string Theme { get; set; } = "preto";
    public string Logo { get; set; } = "exemplo";
    public string CustomLogoKey { get; set; } = "";

    public string SuperUserUsername { get; set; } = "";
    public string SuperUserEmail { get; set; } = "";
    public bool SuperUserDisabled { get; set; }

    public string Plan { get; set; } = "complete";

    public bool Active { get; set; } = true;
    public string InactiveReason { get; set; } = "";

    public int PhotosPerAdLimit { get; set; } = 50;
    public int MaxPhotosLimit { get; set; } = 50;
    public double AiConfidenceIndex { get; set; } = 0.65;

    public double? MlRequestsPerSecondOverride { get; set; }
    public int? MlMaxConcurrentOverride { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public string[] Members { get; set; } = [];
}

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

    public string MlId { get; set; } = "";

    public string Stage { get; set; } = "fotos";
    public string Notes { get; set; } = "";

    public int? TemplateVersion { get; set; }
    public bool? TemplateActive { get; set; }

    public DateTime? TemplateRepublishedAt { get; set; }

    public decimal? MarketPrice { get; set; }

    public string MlSyncStatus { get; set; } = "";
    public string MlSyncMessage { get; set; } = "";

    public string Condition { get; set; } = "novo";

    public string CatalogProductId { get; set; } = "";
    public bool CatalogListing { get; set; }

    public int Visits { get; set; }
    public int SalesCount { get; set; }
    public DateTime? PublishedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public bool TemplateOutdated { get; set; }
}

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

    public bool CanConnectMercadoLivre { get; set; }

    public bool CanUseBarcodeLookup { get; set; }

    public bool CanUseCatalogDispute { get; set; }

    public bool CanUseAiPhoto { get; set; }

    public string ConnectionMethod { get; set; } = "password";

    public string SecondFactor { get; set; } = "none";

    public DateTime? UpdatedAt { get; set; }
}

public class Credential
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string CompanyId { get; set; } = "";
    public string Role { get; set; } = "comum";
    public string PasswordHash { get; set; } = "";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class CredentialRequest
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public string Username { get; set; } = "";
    public string Type { get; set; } = "senha";
    public string NewUsername { get; set; } = "";
    public string Status { get; set; } = "aguardando_aprovacao";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Settings
{
    public int Id { get; set; } = 1;
    public string InitialRegistrationField { get; set; } = "fotos";
    public string Appearance { get; set; } = "preto";

    public bool TemplateActive { get; set; } = true;
    public string TemplateHtml { get; set; } = "";
    public int TemplateVersion { get; set; } = 1;

    public decimal SaleFeePercent { get; set; } = 17m;

    public int ItemsPerPage { get; set; } = 10;

    public int ItemsPerPagePrices { get; set; } = 10;

    public int ItemsPerPageReports { get; set; } = 10;

    public int ItemsPerPageRepublish { get; set; } = 10;

    public int ItemsPerPageCatalog { get; set; } = 5;

    public double? MlRequestsPerSecondPerCompany { get; set; }
    public int? MlMaxConcurrentPerCompany { get; set; }
    public int? MlMaxConcurrentRequests { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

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

public class StoredFile
{
    public string Key { get; set; } = "";
    public string MimeType { get; set; } = "application/octet-stream";
    public string ContentBase64 { get; set; } = "";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public static class DomainRules
{
    public static readonly string[] AllStages =
        ["fotos", "cadastro", "revisao", "publicado", "pausado", "finalizado"];

    public static bool IsIdentityOutdated(Ad ad, Settings currentSettings)
    {
        if (ad.Stage is not ("publicado" or "pausado")) return false;
        return (ad.TemplateVersion ?? 1) != currentSettings.TemplateVersion
            || (ad.TemplateActive ?? true) != currentSettings.TemplateActive;
    }

    public const string PlanBasic = "basic";
    public const string PlanMedium = "medium";
    public const string PlanComplete = "complete";

    public static bool IsValidPlan(string plan) =>
        plan is PlanBasic or PlanMedium or PlanComplete;

    public static void GrantAllPermissions(UserPermission user) =>
        GrantPlanPermissions(user, PlanComplete);

    public static void GrantPlanPermissions(UserPermission user, string plan)
    {
        var medium = plan is PlanMedium or PlanComplete;
        var complete = plan is PlanComplete;

        user.CanCreateAds = user.CanPublishAds = user.CanChangePrice =
        user.CanEditBanner = user.CanViewReports =
        user.CanAnswerQuestions = user.CanConnectMercadoLivre = true;

        user.CanValidatePrice = user.CanUseBarcodeLookup =
        user.CanUseCatalogDispute = user.CanEditIdentity =
        user.CanEditMargin = medium;

        user.CanUseAiPhoto = user.CanUseAnswerSuggestion =
        user.CanEditAiIndex = user.CanEditPhotoLimit = complete;
        user.UpdatedAt = DateTime.UtcNow;
    }

    public static bool PlanAllows(string plan, Func<UserPermission, bool> flag)
    {
        var probe = new UserPermission();
        GrantPlanPermissions(probe, plan);
        return flag(probe);
    }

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

public class AdQuestion
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public int AdId { get; set; }
    public string MlQuestionId { get; set; } = "";
    public string BuyerUsername { get; set; } = "";
    public string QuestionText { get; set; } = "";

    public string Status { get; set; } = "pending";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class AdQuestionAnswer
{
    public int Id { get; set; }
    public int QuestionId { get; set; }
    public string AnswerText { get; set; } = "";
    public string AnsweredBy { get; set; } = "";

    public string Source { get; set; } = "manual";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class CompetitionReading
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public int AdId { get; set; }
    public string CatalogProductId { get; set; } = "";

    public string Status { get; set; } = "listed";
    public decimal? PriceToWin { get; set; }
    public decimal CurrentPrice { get; set; }
    public double VisitShare { get; set; }
    public int CompetitorsSharingFirstPlace { get; set; }

    public string Boosts { get; set; } = "";
    public string WinnerSeller { get; set; } = "";
    public decimal? WinnerPrice { get; set; }
    public DateTime ReadAt { get; set; } = DateTime.UtcNow;
}

public class PriceDiagnostic
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public int AdId { get; set; }
    public string Kind { get; set; } = "review";

    public string Severity { get; set; } = "ok";
    public string Reason { get; set; } = "";
    public decimal? SuggestedPrice { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class UserPreference
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public string Username { get; set; } = "";
    public string PreferenceKey { get; set; } = "";
    public string PreferenceValue { get; set; } = "";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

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
