using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record PaginationDto(
    int PageSize,
    int PricePageSize,
    int ReportPageSize,
    int RepublishPageSize,
    int CatalogPageSize);
