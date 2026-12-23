namespace FarolMl.Domain.Interfaces;

public interface IPostSaleService
{
    Task<PostSaleConversationsResponseDto> ListAsync(
        Guid companyId, string search, string filter, int offset,
        int limit, CancellationToken ct = default);
    Task<PostSaleConversationDetailDto> GetAsync(
        Guid conversationId, Guid companyId,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default);
    Task<PostSaleConversationDetailDto> RefreshAsync(
        Guid conversationId, Guid companyId,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default);
    Task<PostSaleMessageDto> SendAsync(
        Guid conversationId, string username,
        SendPostSaleMessageDto dto,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default);
    Task<PostSaleMessageDto> RetryAsync(
        Guid messageId, Guid companyId, string username,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default);
    Task SyncCompanyAsync(
        Guid companyId, CancellationToken ct = default);
    Task SyncUnreadAsync(
        Guid companyId, long sellerId,
        CancellationToken ct = default);
}
