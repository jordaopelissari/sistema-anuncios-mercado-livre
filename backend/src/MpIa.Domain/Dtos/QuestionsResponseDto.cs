using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record QuestionsResponseDto(
    IReadOnlyList<QuestionDto> Questions,
    long Total,
    long PendingTotal);
