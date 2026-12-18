namespace FarolMl.Domain;

public record SyncAdRow(
    int Id, string CompanyId, string Title, string MlId, string Stage,
    decimal Price, string Condition, string CatalogProductId,
    bool CatalogListing, int Visits, int SalesCount,
    DateTime? PublishedAt, DateTime CreatedAt);
