namespace FarolMl.Domain;

public record MlQuestionSnapshot(
    string MlQuestionId, string MlItemId, string BuyerUsername,
    string QuestionText, string Status, DateTime CreatedAt,
    string AnswerText = "", DateTime? AnsweredAt = null);
