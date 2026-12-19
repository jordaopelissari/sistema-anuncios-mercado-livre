namespace FarolMl.Domain;

public record SystemCounts(
    long Companies, long Users, long Credentials, long Ads,
    long Requests, long CatalogItems, long Files);
