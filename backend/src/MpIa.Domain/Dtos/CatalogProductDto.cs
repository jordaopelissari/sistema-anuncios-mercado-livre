using System.Text.Json.Serialization;

namespace MpIa.Domain;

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
