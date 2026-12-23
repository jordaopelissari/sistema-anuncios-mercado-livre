using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record QuestionDto(
    Guid Id,
    Guid AdId,
    string AdTitle,
    Guid? PhotoKey,
    string BuyerUsername,
    string QuestionText,
    string Status,
    DateTime CreatedAt,
    string AnswerText,
    string AnsweredBy,
    string AnswerSource,
    DateTime? AnsweredAt,
    string AnswerSyncStatus = "",
    string AnswerSyncMessage = "");
