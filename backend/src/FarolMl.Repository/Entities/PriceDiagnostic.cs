namespace FarolMl.Repository.Entities;

public class PriceDiagnostic
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public int AdId { get; set; }
    public string Kind { get; set; } = "review";

    public string Severity { get; set; } = "ok";
    public string Reason { get; set; } = "";
    public decimal? SuggestedPrice { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
