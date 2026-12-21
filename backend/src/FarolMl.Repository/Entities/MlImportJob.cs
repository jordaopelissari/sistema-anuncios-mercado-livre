namespace FarolMl.Repository.Entities;

public class MlImportJob
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public string Kind { get; set; } = "import";
    public string Status { get; set; } = "running";
    public int TotalItems { get; set; }
    public int ImportedItems { get; set; }
    public string Message { get; set; } = "";
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? FinishedAt { get; set; }
}
