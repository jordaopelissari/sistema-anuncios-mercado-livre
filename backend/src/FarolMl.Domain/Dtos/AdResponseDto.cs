using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record AdResponseDto(
    Guid Id,
    string Title,
    Guid? PhotoKey,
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
