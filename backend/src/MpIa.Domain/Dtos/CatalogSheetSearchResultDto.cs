using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record CatalogSheetSearchResultDto(
    IReadOnlyList<CatalogSheetDto> Sheets,
    int Total,
    int Offset,
    int Limit);
