namespace FarolMl.Domain.Interfaces;

public interface IMercadoLivreIntegrationService
{
    bool IsLocal { get; }

    Task<CatalogSheetSearchResultDto> SearchCatalogSheetsAsync(
        string companyId, string query, int offset, int limit,
        CancellationToken ct = default);

    Task<CompetitionDto> GetCompetitionAsync(
        SyncAdRow ad, CancellationToken ct = default);

    Task<(int Visits, int SalesCount)> GetAdMetricsAsync(
        SyncAdRow ad, CancellationToken ct = default);

    Task<IReadOnlyList<QuestionRow>> FetchQuestionsAsync(
        string companyId, IReadOnlyList<SyncAdRow> ads,
        CancellationToken ct = default);

    Task AnswerQuestionAsync(
        string companyId, string mlQuestionId, string answerText,
        CancellationToken ct = default);

    Task<decimal?> GetPriceSuggestionAsync(
        SyncAdRow ad, CancellationToken ct = default);

    Task<PublishResult> PublishAdAsync(AdDto ad, CancellationToken ct = default);

    Task<(decimal Market, int Comparables)> ComparePriceAsync(
        int adId, decimal currentPrice, decimal? savedMarketPrice,
        CancellationToken ct = default);

    Task<PublishResult> PauseAdAsync(
        string companyId, string mlId, CancellationToken ct = default);

    Task<IReadOnlyList<string>> ListSellerItemIdsAsync(
        string companyId, CancellationToken ct = default);

    Task<IReadOnlyList<MlItemSnapshot>> GetItemsAsync(
        string companyId, IReadOnlyList<string> mlIds,
        CancellationToken ct = default);

    Task<MlItemSnapshot?> GetItemAsync(
        string companyId, string mlId, CancellationToken ct = default);

    Task<MlQuestionSnapshot?> GetQuestionAsync(
        string companyId, string mlQuestionId,
        CancellationToken ct = default);
}
