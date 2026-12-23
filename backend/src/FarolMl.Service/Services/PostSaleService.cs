using FarolMl.Domain;
using FarolMl.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace FarolMl.Service.Services;

public sealed class PostSaleService(
    IPostSaleRepository postSale,
    IMercadoLivreIntegrationService integration,
    IMercadoLivreOutboxService outbox,
    IMlConnectionRepository connections,
    ILogger<PostSaleService> log) : IPostSaleService
{
    public async Task<PostSaleConversationsResponseDto> ListAsync(
        Guid companyId, string search, string filter, int offset,
        int limit, CancellationToken ct = default)
    {
        var (rows, total, unreadTotal) =
            await postSale.ListConversationsAsync(
                companyId, (search ?? "").Trim(),
                filter == "unread" ? "unread" : "all",
                Math.Max(0, offset), Math.Clamp(limit, 1, 100), ct);
        return new PostSaleConversationsResponseDto(
            rows, total, unreadTotal, integration.IsLocal);
    }

    public async Task<PostSaleConversationDetailDto> GetAsync(
        Guid conversationId, Guid companyId,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default)
    {
        var conversation = await GetOwnedAsync(
            conversationId, allowedStoreIds, ct);
        EnsureCompany(conversation.CompanyId, companyId);
        await postSale.MarkConversationReadAsync(conversationId, ct);
        return await DetailAsync(
            conversation with { UnreadCount = 0 }, "", ct);
    }

    public async Task<PostSaleConversationDetailDto> RefreshAsync(
        Guid conversationId, Guid companyId,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default)
    {
        var conversation = await GetOwnedAsync(
            conversationId, allowedStoreIds, ct);
        EnsureCompany(conversation.CompanyId, companyId);
        var refreshError = "";
        try
        {
            var sellerId = await SellerIdAsync(
                conversation.CompanyId, ct);
            await FetchConversationMessagesAsync(
                conversation, sellerId, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            refreshError = ex.Message;
            log.LogWarning(ex,
                "Pós-venda: conversa {ConversationId} não " +
                "atualizada no Mercado Livre nesta tentativa.",
                conversationId);
        }
        await postSale.MarkConversationReadAsync(conversationId, ct);
        var updated = await postSale.GetConversationAsync(
            conversationId, ct) ?? conversation;
        return await DetailAsync(
            updated with { UnreadCount = 0 }, refreshError, ct);
    }

    public async Task<PostSaleMessageDto> SendAsync(
        Guid conversationId, string username,
        SendPostSaleMessageDto dto,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default)
    {
        var text = PostSaleMessageRules.ValidateText(dto.Text);
        var conversation = await GetOwnedAsync(
            conversationId, allowedStoreIds, ct);
        if (dto.CompanyId != Guid.Empty
            && dto.CompanyId != conversation.CompanyId)
            throw new AppException(
                "Conversa de outra loja.", "forbidden", 403);
        var sellerId = await SellerIdAsync(conversation.CompanyId, ct);
        var recipient = PostSaleMessageRules.RecipientForReply(
            conversation.RecipientUserId, conversation.BuyerId);
        if (recipient == 0)
            throw new AppException(
                "Ainda não identificamos o destinatário desta " +
                "conversa no Mercado Livre. Atualize a conversa " +
                "e tente de novo.");
        var messageId = Guid.CreateVersion7();
        await postSale.CreateLocalMessageAsync(new PostSaleMessageDto(
            messageId, conversation.CompanyId, conversation.Id, "",
            "seller", sellerId, recipient, text, "queued",
            "Mensagem na fila de envio ao Mercado Livre.",
            username, null, DateTime.UtcNow, DateTime.UtcNow), ct);
        await outbox.EnqueueSendPostSaleMessageAsync(
            conversation.CompanyId,
            new SendPostSaleMessageCommandPayload(
                Guid.CreateVersion7(), messageId, conversation.Id,
                conversation.PackId, sellerId, recipient, text,
                username),
            ct);
        return await postSale.GetMessageAsync(messageId, ct)
            ?? throw new AppException(
                "Mensagem não encontrada.", "not_found", 404);
    }

    public async Task<PostSaleMessageDto> RetryAsync(
        Guid messageId, Guid companyId, string username,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default)
    {
        var message = await postSale.GetMessageAsync(messageId, ct);
        if (message is null
            || (allowedStoreIds is not null
                && !allowedStoreIds.Contains(message.CompanyId)))
            throw new AppException(
                "Mensagem não encontrada.", "not_found", 404);
        EnsureCompany(message.CompanyId, companyId);
        if (message.SyncStatus != "failed")
            throw new AppException(
                "Só dá para reenviar mensagem que falhou; esta " +
                "está na fila, enviando ou já foi enviada.");
        var conversation = await GetOwnedAsync(
            message.ConversationId, allowedStoreIds, ct);
        var sellerId = await SellerIdAsync(conversation.CompanyId, ct);
        var recipient = PostSaleMessageRules.RecipientForReply(
            conversation.RecipientUserId,
            message.RecipientUserId != 0
                ? message.RecipientUserId
                : conversation.BuyerId);
        await postSale.SetMessageSyncAsync(
            message.Id, "queued",
            "Mensagem na fila de envio ao Mercado Livre.",
            "", null, ct);
        await outbox.EnqueueSendPostSaleMessageAsync(
            conversation.CompanyId,
            new SendPostSaleMessageCommandPayload(
                Guid.CreateVersion7(), message.Id, conversation.Id,
                conversation.PackId, sellerId, recipient,
                message.MessageText, username),
            ct);
        return await postSale.GetMessageAsync(message.Id, ct)
            ?? message;
    }

    public async Task SyncCompanyAsync(
        Guid companyId, CancellationToken ct = default)
    {
        if (integration.IsLocal) return;
        var connection = await connections.GetConnectionAsync(
            companyId, ct);
        if (connection is not { Status: "connected" }) return;
        var orders = await integration.GetRecentOrdersForPostSaleAsync(
            companyId, connection.MlUserId, ct);
        foreach (var group in orders.GroupBy(order => order.PackId))
        {
            var order = group.First();
            await postSale.UpsertConversationAsync(
                ConversationFromOrder(companyId, order), ct);
        }
        await SyncUnreadAsync(companyId, connection.MlUserId, ct);
    }

    public async Task SyncUnreadAsync(
        Guid companyId, long sellerId, CancellationToken ct = default)
    {
        if (integration.IsLocal || sellerId == 0) return;
        var unread = await integration.GetUnreadPostSaleAsync(
            companyId, sellerId, ct);
        foreach (var item in unread.Take(20))
        {
            var conversation = await postSale
                .GetConversationByPackAsync(companyId, item.PackId, ct);
            if (conversation is null)
            {
                var id = await postSale.UpsertConversationAsync(
                    new PostSaleConversationDto(
                        Guid.Empty, companyId, item.PackId, "", 0, "",
                        0, "", "", "", "", "", null, 0, null, "", "",
                        DateTime.UtcNow, DateTime.UtcNow), ct);
                conversation = await postSale.GetConversationAsync(
                    id, ct);
                if (conversation is null) continue;
            }
            await FetchConversationMessagesAsync(
                conversation, sellerId, ct);
            await postSale.SetConversationUnreadAsync(
                companyId, item.PackId, item.UnreadCount, ct);
        }
    }

    private async Task FetchConversationMessagesAsync(
        PostSaleConversationDto conversation, long sellerId,
        CancellationToken ct)
    {
        var messages = await integration.GetPostSaleMessagesAsync(
            conversation.CompanyId, conversation.PackId, sellerId, ct);
        foreach (var message in messages)
        {
            if (message.MlMessageId.Length == 0) continue;
            var direction = PostSaleMessageRules.Direction(
                message.SenderUserId, sellerId,
                conversation.BuyerId);
            await postSale.UpsertMlMessageAsync(
                new PostSaleMessageDto(
                    Guid.Empty, conversation.CompanyId,
                    conversation.Id, message.MlMessageId, direction,
                    message.SenderUserId, message.RecipientUserId,
                    message.Text,
                    direction == "seller" ? "sent" : "", "", "",
                    message.CreatedAt, DateTime.UtcNow,
                    DateTime.UtcNow), ct);
        }
    }

    private async Task<long> SellerIdAsync(
        Guid companyId, CancellationToken ct)
    {
        if (integration.IsLocal)
            throw new AppException(
                "Integração local/mock ativa: conecte a loja ao " +
                "Mercado Livre real para usar o pós-venda.",
                "ml_link_required", 403);
        var connection = await connections.GetConnectionAsync(
            companyId, ct);
        if (connection is not { Status: "connected" }
            || connection.MlUserId == 0)
            throw new AppException(
                "Conecte a loja ao Mercado Livre para usar o " +
                "chat pós-venda.",
                "ml_link_required", 403);
        return connection.MlUserId;
    }

    private static void EnsureCompany(
        Guid actualCompanyId, Guid requestedCompanyId)
    {
        if (requestedCompanyId != Guid.Empty
            && actualCompanyId != requestedCompanyId)
            throw new AppException(
                "Conversa não encontrada.", "not_found", 404);
    }

    private async Task<PostSaleConversationDto> GetOwnedAsync(
        Guid conversationId,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct)
    {
        var conversation = await postSale.GetConversationAsync(
            conversationId, ct);
        if (conversation is null
            || (allowedStoreIds is not null
                && !allowedStoreIds.Contains(conversation.CompanyId)))
            throw new AppException(
                "Conversa não encontrada.", "not_found", 404);
        return conversation;
    }

    private async Task<PostSaleConversationDetailDto> DetailAsync(
        PostSaleConversationDto conversation, string refreshError,
        CancellationToken ct)
    {
        var messages = await postSale.ListMessagesAsync(
            conversation.Id, 0, 200, ct);
        return new PostSaleConversationDetailDto(
            conversation, messages, refreshError);
    }

    private static PostSaleConversationDto ConversationFromOrder(
        Guid companyId, PostSaleOrderSnapshot order) => new(
        Guid.Empty, companyId, order.PackId, order.OrderId,
        order.BuyerId, order.BuyerNickname, order.BuyerId,
        order.ProductTitle, order.MlItemId, order.OrderStatus,
        order.ShipmentStatus, order.ShipmentSubstatus, null, 0,
        null, "", "", DateTime.UtcNow, DateTime.UtcNow);
}
