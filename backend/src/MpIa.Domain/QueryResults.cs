namespace MpIa.Domain;

// ─────────────────────────────────────────────────────────────────────────────
// Query-result shapes returned by the stored routines (RETURNS TABLE).
// Plain data: the repository maps them with Dapper and the services
// consume them. Property names match the routines' output columns
// (snake_case → PascalCase via Dapper's MatchNamesWithUnderscores).
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>Counts of the card list of a company (sp_ads_counts).</summary>
public record AdCounts(
    long Photos, long Registration, long Review, long Published,
    long Paused, long Finished, long Total, long Filtered);

/// <summary>One row of price analysis (sp_prices_analysis).</summary>
public record PriceAnalysisRow(
    int Id, string Title, string PhotoKey, string MlId, string Stage,
    decimal Price, decimal? MarketPrice, string MlSyncStatus,
    string MlSyncMessage, DateTime UpdatedAt,
    string Condition, string CatalogProductId, bool CatalogListing,
    int Visits, int SalesCount, DateTime? PublishedAt, DateTime CreatedAt);

/// <summary>One buyer question with its ad and latest answer
/// (sp_questions_list / sp_question_get).</summary>
public record QuestionRow(
    int Id, string CompanyId, int AdId, string AdTitle, string PhotoKey,
    string MlQuestionId, string BuyerUsername, string QuestionText,
    string Status, DateTime CreatedAt, DateTime UpdatedAt,
    string AnswerText, string AnsweredBy, string AnswerSource,
    DateTime? AnsweredAt);

/// <summary>One published ad the sync job collects metrics for
/// (sp_ads_for_sync).</summary>
public record SyncAdRow(
    int Id, string CompanyId, string Title, string MlId, string Stage,
    decimal Price, string Condition, string CatalogProductId,
    bool CatalogListing, int Visits, int SalesCount,
    DateTime? PublishedAt, DateTime CreatedAt);

/// <summary>One item of the bulk-republish result (sp_ads_republish_batch).</summary>
public record RepublishItem(int Id, bool Republished, string Message);

/// <summary>Platform counts (status / integration screen, sp_counts).</summary>
public record SystemCounts(
    long Companies, long Users, long Credentials, long Ads,
    long Requests, long CatalogItems, long Files);
