using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public class AnswerQuestionDto
{
    public string CompanyId { get; set; } = "";
    public string AnswerText { get; set; } = "";

    public string Source { get; set; } = "manual";
}
