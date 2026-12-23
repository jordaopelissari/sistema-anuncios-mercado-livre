namespace FarolMl.Repository.Entities;

public class PostSaleMessage
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public Guid ConversationId { get; set; }
    public string MlMessageId { get; set; } = "";
    public string Direction { get; set; } = "";
    public long SenderUserId { get; set; }
    public long RecipientUserId { get; set; }
    public string Text { get; set; } = "";
    public string SyncStatus { get; set; } = "";
    public string SyncMessage { get; set; } = "";
    public string SentBy { get; set; } = "";
    public DateTime? MlCreatedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
