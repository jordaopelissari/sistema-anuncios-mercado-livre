namespace FarolMl.Domain;

public class MlImportJobDto
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public string Status { get; set; } = "running";
    public int TotalItems { get; set; }
    public int ImportedItems { get; set; }
    public string Message { get; set; } = "";
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? FinishedAt { get; set; }
}
