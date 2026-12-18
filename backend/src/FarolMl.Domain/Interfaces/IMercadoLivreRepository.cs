using System.Data;

namespace FarolMl.Domain.Interfaces;

public interface IMercadoLivreRepository
{
    Task<IReadOnlyList<SyncAdRow>> ListAdsForSyncAsync(
        string companyId, CancellationToken ct = default);
    Task SetAdMetricsAsync(
        int adId, int visits, int salesCount, CancellationToken ct = default);
    Task UpsertQuestionAsync(
        AdQuestionDto question, CancellationToken ct = default);
    Task<(IReadOnlyList<QuestionRow> Questions, long Total, long Pending)>
        ListQuestionsAsync(
            string companyId, string status, int offset, int limit,
            CancellationToken ct = default);
    Task<QuestionRow?> GetQuestionAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<QuestionRow>> ListQuestionHistoryAsync(
        string companyId, int adId, string buyerUsername,
        CancellationToken ct = default);
    Task<int> CountQuestionsByAdAsync(int adId, CancellationToken ct = default);
    Task<IReadOnlyDictionary<int, int>> CountQuestionsByCompanyAsync(
        string companyId, CancellationToken ct = default);
    Task<int> CreateAnswerAsync(
        AdQuestionAnswerDto answer, CancellationToken ct = default);
    Task CreateCompetitionReadingAsync(
        CompetitionReadingDto reading, CancellationToken ct = default);
    Task<IReadOnlyList<CompetitionReadingDto>> ListLatestCompetitionAsync(
        string companyId, CancellationToken ct = default);
    Task ReplacePriceDiagnosticAsync(
        PriceDiagnosticDto diagnostic, CancellationToken ct = default);
    Task<IReadOnlyList<PriceDiagnosticDto>> ListPriceDiagnosticsAsync(
        string companyId, CancellationToken ct = default);
    Task<string> GetUserPreferenceAsync(
        string companyId, string username, string key,
        CancellationToken ct = default);
    Task SetUserPreferenceAsync(
        UserPreferenceDto preference, CancellationToken ct = default);

    Task SeedLocalDemoAsync(CancellationToken ct = default);
}
