namespace FarolMl.Repository.Entities;

public class AdQuestion
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public int AdId { get; set; }
    public string MlQuestionId { get; set; } = "";
    public string BuyerUsername { get; set; } = "";
    public string QuestionText { get; set; } = "";

    public string Status { get; set; } = "pending";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
