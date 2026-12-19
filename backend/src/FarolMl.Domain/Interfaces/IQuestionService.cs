namespace FarolMl.Domain.Interfaces;

public interface IQuestionService
{
    Task<QuestionsResponseDto> ListAsync(
        string companyId, string status, int offset, int limit,
        CancellationToken ct = default);
    Task<IReadOnlyList<QuestionDto>> HistoryAsync(
        string companyId, int adId, string buyerUsername,
        CancellationToken ct = default);
    Task<QuestionDto> AnswerAsync(
        int questionId, string username, AnswerQuestionDto dto,
        CancellationToken ct = default);
    Task<AnswerSuggestionDto> SuggestAnswerAsync(
        int questionId, CancellationToken ct = default);
}
