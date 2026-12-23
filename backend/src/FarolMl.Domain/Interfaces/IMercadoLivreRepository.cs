using System.Data;

namespace FarolMl.Domain.Interfaces;

public interface IMercadoLivreRepository
{
    Task<IReadOnlyList<SyncAdRow>> ListAdsForSyncAsync(
        Guid companyId, CancellationToken ct = default);
    Task SetAdMetricsAsync(
        Guid adId, int visits, int salesCount, CancellationToken ct = default);
    Task UpsertQuestionAsync(
        AdQuestionDto question, CancellationToken ct = default);
    Task<(IReadOnlyList<QuestionRow> Questions, long Total, long Pending)>
        ListQuestionsAsync(
            Guid companyId, string status, int offset, int limit,
            CancellationToken ct = default);
    Task<QuestionRow?> GetQuestionAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<QuestionRow>> ListQuestionHistoryAsync(
        Guid companyId, Guid adId, string buyerUsername,
        CancellationToken ct = default);
    Task<int> CountQuestionsByAdAsync(Guid adId, CancellationToken ct = default);
    Task<IReadOnlyDictionary<Guid, int>> CountQuestionsByCompanyAsync(
        Guid companyId, CancellationToken ct = default);
    Task SetQuestionAnswerSyncAsync(
        Guid questionId, string status, string message,
        CancellationToken ct = default);
    Task<Guid> CreateAnswerAsync(
        AdQuestionAnswerDto answer, CancellationToken ct = default);
    Task CreateCompetitionReadingAsync(
        CompetitionReadingDto reading, CancellationToken ct = default);
    Task<IReadOnlyList<CompetitionReadingDto>> ListLatestCompetitionAsync(
        Guid companyId, CancellationToken ct = default);
    Task ReplacePriceDiagnosticAsync(
        PriceDiagnosticDto diagnostic, CancellationToken ct = default);
    Task<IReadOnlyList<PriceDiagnosticDto>> ListPriceDiagnosticsAsync(
        Guid companyId, CancellationToken ct = default);
    Task<string> GetUserPreferenceAsync(
        Guid companyId, string username, string key,
        CancellationToken ct = default);
    Task SetUserPreferenceAsync(
        UserPreferenceDto preference, CancellationToken ct = default);

    Task SeedLocalDemoAsync(CancellationToken ct = default);
}
