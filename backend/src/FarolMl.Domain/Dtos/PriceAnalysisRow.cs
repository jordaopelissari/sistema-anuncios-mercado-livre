namespace FarolMl.Domain;

public record PriceAnalysisRow(
    int Id, string Title, string PhotoKey, string MlId, string Stage,
    decimal Price, decimal? MarketPrice, string MlSyncStatus,
    string MlSyncMessage, DateTime UpdatedAt,
    string Condition, string CatalogProductId, bool CatalogListing,
    int Visits, int SalesCount, DateTime? PublishedAt, DateTime CreatedAt);
