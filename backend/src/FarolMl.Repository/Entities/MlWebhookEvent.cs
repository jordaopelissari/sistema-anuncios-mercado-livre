namespace FarolMl.Repository.Entities;

public class MlWebhookEvent
{
    public long Id { get; set; }
    public string EventId { get; set; } = "";
    public string Topic { get; set; } = "";
    public string Resource { get; set; } = "";
    public long? MlUserId { get; set; }
    public string CompanyId { get; set; } = "";
    public string Payload { get; set; } = "";
    public string Status { get; set; } = "pending";
    public int Attempts { get; set; }
    public string LastError { get; set; } = "";
    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;
    public DateTime NextAttemptAt { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessedAt { get; set; }
}
