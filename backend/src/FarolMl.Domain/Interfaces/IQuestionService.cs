namespace FarolMl.Domain.Interfaces;

public interface IQuestionService
{
    Task<QuestionsResponseDto> ListAsync(
        Guid companyId, string status, int offset, int limit,
        CancellationToken ct = default);
    Task<IReadOnlyList<QuestionDto>> HistoryAsync(
        Guid companyId, Guid adId, string buyerUsername,
        CancellationToken ct = default);
    Task<QuestionDto> AnswerAsync(
        Guid questionId, string username, AnswerQuestionDto dto,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default);
    Task<AnswerSuggestionDto> SuggestAnswerAsync(
        Guid questionId, IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default);
}
