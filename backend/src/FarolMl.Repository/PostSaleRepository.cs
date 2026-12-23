using AutoMapper;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;
using FarolMl.Repository.Base;

namespace FarolMl.Repository;

public sealed class PostSaleRepository(
    IDbConnectionFactory factory, IMapper mapper)
    : RepositoryBase(factory, mapper), IPostSaleRepository
{
    public Task<Guid> UpsertConversationAsync(
        PostSaleConversationDto conversation,
        CancellationToken ct = default) =>
        QueryFunctionScalarAsync<Guid>(
            "SELECT sp_post_sale_conversation_upsert(@p_company, @p_pack_id, @p_order_id, @p_buyer_id, @p_buyer_nickname, @p_recipient_user_id, @p_product_title, @p_ml_item_id, @p_order_status, @p_shipment_status, @p_shipment_substatus, @p_handling_deadline, @p_now)",
            new
            {
                p_company = conversation.CompanyId,
                p_pack_id = conversation.PackId,
                p_order_id = conversation.OrderId,
                p_buyer_id = conversation.BuyerId,
                p_buyer_nickname = conversation.BuyerNickname,
                p_recipient_user_id = conversation.RecipientUserId,
                p_product_title = conversation.ProductTitle,
                p_ml_item_id = conversation.MlItemId,
                p_order_status = conversation.OrderStatus,
                p_shipment_status = conversation.ShipmentStatus,
                p_shipment_substatus = conversation.ShipmentSubstatus,
                p_handling_deadline = conversation.HandlingDeadline,
                p_now = DateTime.UtcNow,
            }, ct);

    public async Task<(IReadOnlyList<PostSaleConversationDto> Conversations,
        long Total, long UnreadTotal)> ListConversationsAsync(
        Guid companyId, string search, string filter, int offset,
        int limit, CancellationToken ct = default)
    {
        var rows = await QueryFunctionAsync<PostSaleConversationDto>(
            "SELECT * FROM sp_post_sale_conversations_list(@p_company, @p_search, @p_filter, @p_offset, @p_limit)",
            new
            {
                p_company = companyId,
                p_search = search,
                p_filter = filter,
                p_offset = offset,
                p_limit = limit,
            }, ct);
        var counts = await QueryFunctionSingleOrDefaultAsync<
            ConversationCounts>(
            "SELECT * FROM sp_post_sale_conversations_counts(@p_company, @p_search, @p_filter)",
            new
            {
                p_company = companyId,
                p_search = search,
                p_filter = filter,
            }, ct);
        return (rows.ToList(), counts?.Total ?? 0,
            counts?.UnreadTotal ?? 0);
    }

    private sealed record ConversationCounts(
        long Total, long UnreadTotal);

    public Task<PostSaleConversationDto?> GetConversationAsync(
        Guid id, CancellationToken ct = default) =>
        QueryFunctionSingleOrDefaultAsync<PostSaleConversationDto>(
            "SELECT * FROM sp_post_sale_conversation_get(@p_id)",
            new { p_id = id }, ct);

    public Task<PostSaleConversationDto?> GetConversationByPackAsync(
        Guid companyId, string packId, CancellationToken ct = default) =>
        QueryFunctionSingleOrDefaultAsync<PostSaleConversationDto>(
            "SELECT * FROM sp_post_sale_conversation_get_by_pack(@p_company, @p_pack_id)",
            new { p_company = companyId, p_pack_id = packId }, ct);

    public async Task<IReadOnlyList<PostSaleMessageDto>> ListMessagesAsync(
        Guid conversationId, int offset, int limit,
        CancellationToken ct = default)
    {
        var rows = await QueryFunctionAsync<PostSaleMessageDto>(
            "SELECT * FROM sp_post_sale_messages_list(@p_conversation, @p_offset, @p_limit)",
            new
            {
                p_conversation = conversationId,
                p_offset = offset,
                p_limit = limit,
            }, ct);
        return rows.ToList();
    }

    public Task<PostSaleMessageDto?> GetMessageAsync(
        Guid id, CancellationToken ct = default) =>
        QueryFunctionSingleOrDefaultAsync<PostSaleMessageDto>(
            "SELECT * FROM sp_post_sale_message_get(@p_id)",
            new { p_id = id }, ct);

    public Task UpsertMlMessageAsync(
        PostSaleMessageDto message, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_post_sale_message_upsert_ml(@p_company, @p_conversation, @p_ml_message_id, @p_direction, @p_sender_user_id, @p_recipient_user_id, @p_text, @p_ml_created_at, @p_now)",
            new
            {
                p_company = message.CompanyId,
                p_conversation = message.ConversationId,
                p_ml_message_id = message.MlMessageId,
                p_direction = message.Direction,
                p_sender_user_id = message.SenderUserId,
                p_recipient_user_id = message.RecipientUserId,
                p_text = message.MessageText,
                p_ml_created_at = message.MlCreatedAt,
                p_now = DateTime.UtcNow,
            }, ct);

    public Task CreateLocalMessageAsync(
        PostSaleMessageDto message, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_post_sale_message_create_local(@p_id, @p_company, @p_conversation, @p_recipient_user_id, @p_text, @p_sent_by, @p_now)",
            new
            {
                p_id = message.Id,
                p_company = message.CompanyId,
                p_conversation = message.ConversationId,
                p_recipient_user_id = message.RecipientUserId,
                p_text = message.MessageText,
                p_sent_by = message.SentBy,
                p_now = DateTime.UtcNow,
            }, ct);

    public Task SetMessageSyncAsync(
        Guid messageId, string syncStatus, string syncMessage,
        string mlMessageId, DateTime? mlCreatedAt,
        CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_post_sale_message_sync_set(@p_id, @p_sync_status, @p_sync_message, @p_ml_message_id, @p_ml_created_at, @p_now)",
            new
            {
                p_id = messageId,
                p_sync_status = syncStatus,
                p_sync_message = syncMessage,
                p_ml_message_id = mlMessageId,
                p_ml_created_at = mlCreatedAt,
                p_now = DateTime.UtcNow,
            }, ct);

    public Task MarkConversationReadAsync(
        Guid conversationId, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_post_sale_conversation_mark_read(@p_id, @p_now)",
            new { p_id = conversationId, p_now = DateTime.UtcNow }, ct);

    public Task SetConversationUnreadAsync(
        Guid companyId, string packId, int unreadCount,
        CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_post_sale_conversation_unread_set(@p_company, @p_pack_id, @p_unread_count, @p_now)",
            new
            {
                p_company = companyId,
                p_pack_id = packId,
                p_unread_count = unreadCount,
                p_now = DateTime.UtcNow,
            }, ct);
}
