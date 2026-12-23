namespace FarolMl.Domain.Interfaces;

public interface IPostSaleRepository
{
    Task<Guid> UpsertConversationAsync(
        PostSaleConversationDto conversation,
        CancellationToken ct = default);
    Task<(IReadOnlyList<PostSaleConversationDto> Conversations,
        long Total, long UnreadTotal)> ListConversationsAsync(
        Guid companyId, string search, string filter, int offset,
        int limit, CancellationToken ct = default);
    Task<PostSaleConversationDto?> GetConversationAsync(
        Guid id, CancellationToken ct = default);
    Task<PostSaleConversationDto?> GetConversationByPackAsync(
        Guid companyId, string packId, CancellationToken ct = default);
    Task<IReadOnlyList<PostSaleMessageDto>> ListMessagesAsync(
        Guid conversationId, int offset, int limit,
        CancellationToken ct = default);
    Task<PostSaleMessageDto?> GetMessageAsync(
        Guid id, CancellationToken ct = default);
    Task UpsertMlMessageAsync(
        PostSaleMessageDto message, CancellationToken ct = default);
    Task CreateLocalMessageAsync(
        PostSaleMessageDto message, CancellationToken ct = default);
    Task SetMessageSyncAsync(
        Guid messageId, string syncStatus, string syncMessage,
        string mlMessageId, DateTime? mlCreatedAt,
        CancellationToken ct = default);
    Task MarkConversationReadAsync(
        Guid conversationId, CancellationToken ct = default);
    Task SetConversationUnreadAsync(
        Guid companyId, string packId, int unreadCount,
        CancellationToken ct = default);
}
