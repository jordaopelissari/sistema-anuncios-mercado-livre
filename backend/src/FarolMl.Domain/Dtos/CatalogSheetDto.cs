using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record CatalogSheetDto(
    string CatalogProductId,
    string Title,
    Guid? PhotoKey,
    string Condition,
    string PartNumber,
    string Oem,
    string Attributes,
    bool HasPriceDispute);
