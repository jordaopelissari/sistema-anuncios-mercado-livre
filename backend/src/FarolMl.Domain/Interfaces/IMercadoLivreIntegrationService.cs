namespace FarolMl.Domain.Interfaces;

public interface IMercadoLivreIntegrationService
{
    bool IsLocal { get; }

    Task<CatalogSheetSearchResultDto> SearchCatalogSheetsAsync(
        Guid companyId, string query, int offset, int limit,
        CancellationToken ct = default);

    Task<CompetitionDto> GetCompetitionAsync(
        SyncAdRow ad, CancellationToken ct = default);

    Task<(int Visits, int SalesCount)> GetAdMetricsAsync(
        SyncAdRow ad, CancellationToken ct = default);

    Task<IReadOnlyList<QuestionRow>> FetchQuestionsAsync(
        Guid companyId, IReadOnlyList<SyncAdRow> ads,
        CancellationToken ct = default);

    Task AnswerQuestionAsync(
        Guid companyId, string mlQuestionId, string answerText,
        CancellationToken ct = default);

    Task<decimal?> GetPriceSuggestionAsync(
        SyncAdRow ad, CancellationToken ct = default);

    Task<PublishResult> PublishAdAsync(AdDto ad, CancellationToken ct = default);

    Task<(decimal Market, int Comparables)> ComparePriceAsync(
        Guid adId, decimal currentPrice, decimal? savedMarketPrice,
        CancellationToken ct = default);

    Task<PublishResult> PauseAdAsync(
        Guid companyId, string mlId, CancellationToken ct = default);

    Task<IReadOnlyList<string>> ListSellerItemIdsAsync(
        Guid companyId, CancellationToken ct = default);

    Task<IReadOnlyList<MlItemSnapshot>> GetItemsAsync(
        Guid companyId, IReadOnlyList<string> mlIds,
        CancellationToken ct = default);

    Task<MlItemSnapshot?> GetItemAsync(
        Guid companyId, string mlId, CancellationToken ct = default);

    Task<MlQuestionSnapshot?> GetQuestionAsync(
        Guid companyId, string mlQuestionId,
        CancellationToken ct = default);

    Task<IReadOnlyList<DispatchTodayItemDto>> GetDispatchTodayAsync(
        Guid companyId, long mlUserId,
        CancellationToken ct = default);

    Task<IReadOnlyList<PostSaleOrderSnapshot>>
        GetRecentOrdersForPostSaleAsync(
            Guid companyId, long mlUserId,
            CancellationToken ct = default);

    Task<IReadOnlyList<PostSaleUnreadSnapshot>> GetUnreadPostSaleAsync(
        Guid companyId, long sellerId,
        CancellationToken ct = default);

    Task<IReadOnlyList<PostSaleMessageSnapshot>> GetPostSaleMessagesAsync(
        Guid companyId, string packId, long sellerId,
        CancellationToken ct = default);

    Task<PostSaleMessageSnapshot?> GetPostSaleMessageAsync(
        Guid companyId, string mlMessageId,
        CancellationToken ct = default);

    Task<PostSaleMessageSnapshot> SendPostSaleMessageAsync(
        Guid companyId, string packId, long sellerId,
        long recipientUserId, string text,
        CancellationToken ct = default);

    Task<SalesStatusFetchDto> GetSalesStatusAsync(
        Guid companyId, long mlUserId, int periodDays,
        CancellationToken ct = default);
}
