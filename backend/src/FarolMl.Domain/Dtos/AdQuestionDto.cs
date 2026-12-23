namespace FarolMl.Domain;

public class AdQuestionDto
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public Guid AdId { get; set; }
    public string MlQuestionId { get; set; } = "";
    public string BuyerUsername { get; set; } = "";
    public string QuestionText { get; set; } = "";

    public string Status { get; set; } = "pending";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public string AnswerText { get; set; } = "";
    public DateTime? AnsweredAt { get; set; }
}
