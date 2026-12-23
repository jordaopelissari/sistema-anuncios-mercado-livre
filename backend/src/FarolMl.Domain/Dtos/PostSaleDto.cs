using System.ComponentModel.DataAnnotations;

namespace FarolMl.Domain;

public record PostSaleConversationDto(
    Guid Id,
    Guid CompanyId,
    string PackId,
    string OrderId,
    long BuyerId,
    string BuyerNickname,
    long RecipientUserId,
    string ProductTitle,
    string MlItemId,
    string OrderStatus,
    string ShipmentStatus,
    string ShipmentSubstatus,
    DateTime? HandlingDeadline,
    int UnreadCount,
    DateTime? LastMessageAt,
    string LastMessageText,
    string LastMessageDirection,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record PostSaleMessageDto(
    Guid Id,
    Guid CompanyId,
    Guid ConversationId,
    string MlMessageId,
    string Direction,
    long SenderUserId,
    long RecipientUserId,
    string MessageText,
    string SyncStatus,
    string SyncMessage,
    string SentBy,
    DateTime? MlCreatedAt,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record PostSaleConversationsResponseDto(
    IReadOnlyList<PostSaleConversationDto> Conversations,
    long Total,
    long UnreadTotal,
    bool LocalIntegration);

public record PostSaleConversationDetailDto(
    PostSaleConversationDto Conversation,
    IReadOnlyList<PostSaleMessageDto> Messages,
    string RefreshError);

public class SendPostSaleMessageDto
{
    public Guid CompanyId { get; set; }

    [StringLength(350)]
    public string Text { get; set; } = "";
}

public record PostSaleMessageSnapshot(
    string MlMessageId,
    long SenderUserId,
    long RecipientUserId,
    string Text,
    string Status,
    DateTime CreatedAt,
    string PackId = "",
    string OrderId = "");

public record PostSaleUnreadSnapshot(
    string PackId,
    long SellerId,
    int UnreadCount);

public record PostSaleOrderSnapshot(
    string OrderId,
    string PackId,
    long BuyerId,
    string BuyerNickname,
    string ProductTitle,
    string MlItemId,
    string OrderStatus,
    string ShipmentStatus,
    string ShipmentSubstatus,
    DateTime? DateClosed);
