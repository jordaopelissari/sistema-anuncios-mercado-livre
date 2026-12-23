namespace FarolMl.Domain;

public record QuestionRow(
    Guid Id, Guid CompanyId, Guid AdId, string AdTitle, Guid? PhotoKey,
    string MlQuestionId, string BuyerUsername, string QuestionText,
    string Status, DateTime CreatedAt, DateTime UpdatedAt,
    string AnswerText, string AnsweredBy, string AnswerSource,
    DateTime? AnsweredAt, string AnswerSyncStatus = "",
    string AnswerSyncMessage = "");
