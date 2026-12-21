namespace FarolMl.Domain;

public record MlItemSnapshot(
    string MlId, string Title, decimal Price, int Stock, string Sku,
    string Condition, string CatalogProductId, bool CatalogListing,
    string Stage, int SoldQuantity, DateTime? PublishedAt,
    long SellerId = 0);
