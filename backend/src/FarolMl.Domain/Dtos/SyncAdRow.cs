namespace FarolMl.Domain;

public record SyncAdRow(
    Guid Id, Guid CompanyId, string Title, string MlId, string Stage,
    decimal Price, string Condition, string CatalogProductId,
    bool CatalogListing, int Visits, int SalesCount,
    DateTime? PublishedAt, DateTime CreatedAt);
