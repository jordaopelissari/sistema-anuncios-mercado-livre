using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record PaginationDto(
    int PageSize,
    int PricePageSize,
    int ReportPageSize,
    int RepublishPageSize,
    int CatalogPageSize);
