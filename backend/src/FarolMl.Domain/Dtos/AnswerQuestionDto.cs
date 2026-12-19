using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public class AnswerQuestionDto
{
    [StringLength(128)]
    public string CompanyId { get; set; } = "";
    [StringLength(5000)]
    public string AnswerText { get; set; } = "";

    [StringLength(32)]
    public string Source { get; set; } = "manual";
}
