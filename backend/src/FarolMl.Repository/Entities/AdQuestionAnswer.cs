namespace FarolMl.Repository.Entities;

public class AdQuestionAnswer
{
    public int Id { get; set; }
    public int QuestionId { get; set; }
    public string AnswerText { get; set; } = "";
    public string AnsweredBy { get; set; } = "";

    public string Source { get; set; } = "manual";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
