namespace MpIa.Service;

// ─────────────────────────────────────────────────────────────────────────────
// DTOs — tudo o que trafega na API. NENHUMA entidade do domínio sai da
// camada de serviço: o AutoMapper (Mapping/MappingProfile.cs) converte
// entidade → DTO e o controller só recebe/devolve DTO.
// Serialização snake_case (ex.: photo_key, template_outdated) é global,
// configurada no Program.cs da Api — aqui os nomes seguem o C# (PascalCase).
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>Um anúncio no formato que o front espera (o antigo `adShape`).</summary>
public record AnuncioDto(
    int Id,
    string Title,
    string? PhotoKey,
    decimal? Price,
    int? Stock,
    string? Sku,
    string? Barcode,
    string? PartNumber,
    string? OemCode,
    string? MlId,
    string Stage,
    string? Notes,
    int? TemplateVersion,
    bool? TemplateEnabled,
    bool TemplateOutdated,
    DateTime? TemplateRepublishedAt,
    decimal? MarketPrice,
    string? MlSyncStatus,
    string? MlSyncMessage,
    DateTime CreatedAt,
    DateTime UpdatedAt);

/// <summary>Campos editáveis de um anúncio (criar/atualizar). Só os campos
/// enviados são aplicados — os demais mantêm o valor atual.</summary>
public class AnuncioUpsertDto
{
    public string? StoreId { get; set; }
    public string? Title { get; set; }
    public string? PhotoKey { get; set; }
    public decimal? Price { get; set; }
    public int? Stock { get; set; }
    public string? Sku { get; set; }
    public string? Barcode { get; set; }
    public string? PartNumber { get; set; }
    public string? OemCode { get; set; }
    public string? MlId { get; set; }
    public string? Stage { get; set; }
    public string? Notes { get; set; }
    // Presente no JSON quando o campo foi enviado (mesmo que null):
    // distingue "não enviado" de "limpar o campo".
    public HashSet<string> CamposEnviados { get; set; } = [];
}

public record ListAdsResponseDto(
    IReadOnlyList<AnuncioDto> Ads,
    Dictionary<string, long> Counts,
    long Total,
    long FilteredTotal,
    int Offset,
    long Limit);

public record ReportResponseDto(IReadOnlyList<AnuncioDto> Ads, long Total);

public record RepublishItemDto(int Id, bool Republished, string Message);

public record RepublishResponseDto(
    IReadOnlyList<RepublishItemDto> Results,
    int RepublishedCount,
    int TemplateVersion);

public record LojaDto(
    string Id,
    string Name,
    string Tagline,
    string Theme,
    string Logo,
    string? CustomLogoUrl,
    string ManagerUsername,
    string? ManagerEmail,
    bool ManagerDisabled,
    bool Active,
    string? InactiveReason,
    IReadOnlyList<string> Members,
    int UserCount,
    int UserLimit);

public record BannerDto(
    string StoreId,
    string StoreName,
    string Tagline,
    string Theme,
    string Logo,
    string? CustomLogoUrl);

public class UpdateBannerDto
{
    public string StoreName { get; set; } = "";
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
    string? SenhaGerada,
    bool KeycloakProvisioned);

public record UserPermissionsDto(
    string Username,
    string? Email,
    bool CreateAds,
    bool PublishAds,
    bool ChangePrice,
    bool EditIdentity,
    bool EditBanner,
    bool EditMargin,
    bool EditPhotoLimit,
    bool EditAiThreshold,
    bool ValidatePrice,
    bool ViewReports);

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
}

public record CredentialRequestDto(
    int Id,
    string StoreId,
    string Username,
    string Kind,
    string? NewUsername,
    string Status,
    DateTime CreatedAt);

public record AdTemplateDto(bool Enabled, string Html, int Version);

public record PaginationDto(
    int PageSize,
    int PricePageSize,
    int ReportPageSize,
    int RepublishPageSize);

public record SettingsDto(
    string CadastroStartField,
    string Appearance,
    AdTemplateDto AdTemplate,
    decimal SalesFeePercent,
    int PhotoLimitPerAd,
    int PhotoLimitMax,
    double AiConfidenceThreshold,
    PaginationDto Pagination);

public class UpdateSettingsDto
{
    public string? CadastroStartField { get; set; }
    public string? Appearance { get; set; }
    public int? PageSize { get; set; }
    public int? PricePageSize { get; set; }
    public int? ReportPageSize { get; set; }
    public int? RepublishPageSize { get; set; }
    public decimal? SalesFeePercent { get; set; }
    public bool? AdTemplateEnabled { get; set; }
    public string? AdTemplateHtml { get; set; }
    public string? StoreId { get; set; }
    public int? PhotoLimitPerAd { get; set; }
    public int? PhotoLimitMax { get; set; }
    public double? AiConfidenceThreshold { get; set; }
    public HashSet<string> CamposEnviados { get; set; } = [];
}

public record UpdateSettingsResponseDto(bool Ok, bool TemplateChanged, int TemplateVersion);

public record IntegrationDto(
    string? ApiBaseUrl,
    string KeycloakUrl,
    bool RedisEnabled,
    string Mode);

public record StatusStepDto(string Key, string Label, string Status, string Detail);

public record StatusResponseDto(string Mode, IReadOnlyList<StatusStepDto> Steps);

public record ContagensDto(
    long Lojas,
    long Usuarios,
    long Credenciais,
    long Anuncios,
    long Solicitacoes,
    long Catalogos,
    long Arquivos);

public record PriceAnalysisItemDto(
    int Id,
    string Title,
    string? PhotoKey,
    string? MlId,
    bool Active,
    decimal Price,
    decimal MarketPrice,
    decimal BandMin,
    decimal BandMax,
    int Comparables,
    decimal DeviationPct,
    string Status,
    string? MlSyncStatus,
    string? MlSyncMessage);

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
    string? PhotoKey);

public record LookupResponseDto(bool Found, CatalogProductDto? Product);

public record IdentifyResponseDto(
    string Titulo,
    double Confianca,
    bool PrecisaSegundaOpiniao,
    string? PartNumber,
    string? Oem,
    string Observacao);

public record MeDto(string Username, string Role, string? StoreId, string? Email);

public class LegacyLoginDto
{
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
}

public record LegacyLoginResponseDto(bool Ok, string? Username, string? Role, string? Token);
