using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record QuestionDto(
    int Id,
    int AdId,
    string AdTitle,
    string PhotoKey,
    string BuyerUsername,
    string QuestionText,
    string Status,
    DateTime CreatedAt,
    string AnswerText,
    string AnsweredBy,
    string AnswerSource,
    DateTime? AnsweredAt);
