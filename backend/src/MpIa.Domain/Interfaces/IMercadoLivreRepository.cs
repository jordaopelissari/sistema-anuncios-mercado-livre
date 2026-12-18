using System.Data;

namespace MpIa.Domain.Interfaces;

public interface IMercadoLivreRepository
{
    Task<IReadOnlyList<SyncAdRow>> ListAdsForSyncAsync(
        string companyId, CancellationToken ct = default);
    Task SetAdMetricsAsync(
        int adId, int visits, int salesCount, CancellationToken ct = default);
    Task UpsertQuestionAsync(
        AdQuestion question, CancellationToken ct = default);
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
        AdQuestionAnswer answer, CancellationToken ct = default);
    Task CreateCompetitionReadingAsync(
        CompetitionReading reading, CancellationToken ct = default);
    Task<IReadOnlyList<CompetitionReading>> ListLatestCompetitionAsync(
        string companyId, CancellationToken ct = default);
    Task ReplacePriceDiagnosticAsync(
        PriceDiagnostic diagnostic, CancellationToken ct = default);
    Task<IReadOnlyList<PriceDiagnostic>> ListPriceDiagnosticsAsync(
        string companyId, CancellationToken ct = default);
    Task<string> GetUserPreferenceAsync(
        string companyId, string username, string key,
        CancellationToken ct = default);
    Task SetUserPreferenceAsync(
        UserPreference preference, CancellationToken ct = default);

    Task SeedLocalDemoAsync(CancellationToken ct = default);
}
