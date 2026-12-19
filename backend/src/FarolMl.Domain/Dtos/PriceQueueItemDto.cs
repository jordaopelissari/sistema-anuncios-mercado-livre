using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record PriceQueueItemDto(
    Guid Id,
    string Title,
    Guid? PhotoKey,
    string MlId,
    string Condition,
    bool CatalogListing,
    decimal Price,
    string Severity,
    string Reason,
    decimal? SuggestedPrice,
    CompetitionDto? Competition,
    int DaysPublished,
    int Visits,
    int Questions,
    int SalesCount);
