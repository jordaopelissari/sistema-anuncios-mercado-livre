namespace FarolMl.Repository.Entities;

public class PostSaleConversation
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public string PackId { get; set; } = "";
    public string OrderId { get; set; } = "";
    public long BuyerId { get; set; }
    public string BuyerNickname { get; set; } = "";
    public long RecipientUserId { get; set; }
    public string ProductTitle { get; set; } = "";
    public string MlItemId { get; set; } = "";
    public string OrderStatus { get; set; } = "";
    public string ShipmentStatus { get; set; } = "";
    public string ShipmentSubstatus { get; set; } = "";
    public DateTime? HandlingDeadline { get; set; }
    public int UnreadCount { get; set; }
    public DateTime? LastMessageAt { get; set; }
    public string LastMessageText { get; set; } = "";
    public string LastMessageDirection { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
