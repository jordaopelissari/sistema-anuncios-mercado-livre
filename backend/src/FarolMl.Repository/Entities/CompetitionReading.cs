namespace FarolMl.Repository.Entities;

public class CompetitionReading
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public Guid AdId { get; set; }
    public string CatalogProductId { get; set; } = "";

    public string Status { get; set; } = "listed";
    public decimal? PriceToWin { get; set; }
    public decimal CurrentPrice { get; set; }
    public double VisitShare { get; set; }
    public int CompetitorsSharingFirstPlace { get; set; }

    public string Boosts { get; set; } = "";
    public string WinnerSeller { get; set; } = "";
    public decimal? WinnerPrice { get; set; }
    public DateTime ReadAt { get; set; } = DateTime.UtcNow;
}
