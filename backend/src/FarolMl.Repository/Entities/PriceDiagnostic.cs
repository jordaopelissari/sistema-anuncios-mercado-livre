namespace FarolMl.Repository.Entities;

public class PriceDiagnostic
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public Guid AdId { get; set; }
    public string Kind { get; set; } = "review";

    public string Severity { get; set; } = "ok";
    public string Reason { get; set; } = "";
    public decimal? SuggestedPrice { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
