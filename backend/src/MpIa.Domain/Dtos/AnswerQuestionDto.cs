using System.Text.Json.Serialization;

namespace MpIa.Domain;

public class AnswerQuestionDto
{
    public string CompanyId { get; set; } = "";
    public string AnswerText { get; set; } = "";

    public string Source { get; set; } = "manual";
}
