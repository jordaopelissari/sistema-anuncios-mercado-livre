namespace FarolMl.Domain;

public record QuestionRow(
    int Id, string CompanyId, int AdId, string AdTitle, string PhotoKey,
    string MlQuestionId, string BuyerUsername, string QuestionText,
    string Status, DateTime CreatedAt, DateTime UpdatedAt,
    string AnswerText, string AnsweredBy, string AnswerSource,
    DateTime? AnsweredAt);
