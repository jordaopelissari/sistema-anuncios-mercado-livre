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

    public bool Active { get; set; } = true;
    public string InactiveReason { get; set; } = "";

    // Company limits (granted by the platform admin to the super user).
    public int PhotosPerAdLimit { get; set; } = 50;
    public int MaxPhotosLimit { get; set; } = 50;     // ceiling given by the admin
    public double AiConfidenceIndex { get; set; } = 0.65;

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
    public string Appearance { get; set; } = "branco";           // branco | preto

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

    /// <summary>Ready-made permission sets (single source — no loose flag in code).</summary>
    public static void GrantAllPermissions(UserPermission user)
    {
        user.CanCreateAds = user.CanPublishAds = user.CanChangePrice =
        user.CanEditIdentity = user.CanEditBanner = user.CanEditMargin = user.CanEditPhotoLimit =
        user.CanEditAiIndex = user.CanValidatePrice = user.CanViewReports = true;
        user.UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>New users start with no EDIT permission — seeing the
    /// ads belongs to everyone, it is not a permission; the super user
    /// grants the rest.</summary>
    public static void GrantDefaultPermissionsForNewUser(UserPermission user)
    {
        user.CanCreateAds = user.CanPublishAds = user.CanChangePrice = user.CanEditIdentity =
        user.CanEditBanner = user.CanEditMargin = user.CanEditPhotoLimit = user.CanEditAiIndex =
        user.CanValidatePrice = user.CanViewReports = false;
        user.UpdatedAt = DateTime.UtcNow;
    }
}
