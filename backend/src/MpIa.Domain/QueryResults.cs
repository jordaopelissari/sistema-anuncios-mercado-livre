namespace MpIa.Domain;

public record AdCounts(
    long Photos, long Registration, long Review, long Published,
    long Paused, long Finished, long Total, long Filtered);

public record PriceAnalysisRow(
    int Id, string Title, string PhotoKey, string MlId, string Stage,
    decimal Price, decimal? MarketPrice, string MlSyncStatus,
    string MlSyncMessage, DateTime UpdatedAt,
    string Condition, string CatalogProductId, bool CatalogListing,
    int Visits, int SalesCount, DateTime? PublishedAt, DateTime CreatedAt);

public record QuestionRow(
    int Id, string CompanyId, int AdId, string AdTitle, string PhotoKey,
    string MlQuestionId, string BuyerUsername, string QuestionText,
    string Status, DateTime CreatedAt, DateTime UpdatedAt,
    string AnswerText, string AnsweredBy, string AnswerSource,
    DateTime? AnsweredAt);

public record SyncAdRow(
    int Id, string CompanyId, string Title, string MlId, string Stage,
    decimal Price, string Condition, string CatalogProductId,
    bool CatalogListing, int Visits, int SalesCount,
    DateTime? PublishedAt, DateTime CreatedAt);

public record RepublishItem(int Id, bool Republished, string Message);

public record SystemCounts(
    long Companies, long Users, long Credentials, long Ads,
    long Requests, long CatalogItems, long Files);
