namespace MpIa.Domain;

public record MlQuestionSnapshot(
    string MlQuestionId, string MlItemId, string BuyerUsername,
    string QuestionText, string Status, DateTime CreatedAt);
