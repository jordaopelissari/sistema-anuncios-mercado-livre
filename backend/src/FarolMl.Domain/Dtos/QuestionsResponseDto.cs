using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record QuestionsResponseDto(
    IReadOnlyList<QuestionDto> Questions,
    long Total,
    long PendingTotal);
