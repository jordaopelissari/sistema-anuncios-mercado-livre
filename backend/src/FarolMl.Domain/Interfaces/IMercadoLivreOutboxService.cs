namespace FarolMl.Domain.Interfaces;

public interface IMercadoLivreOutboxService
{
    Task EnqueuePublishAdAsync(AdDto ad, CancellationToken ct = default);
    Task EnqueuePauseAdAsync(
        Guid companyId, Guid adId, string mlId,
        CancellationToken ct = default);
    Task EnqueueUpdateAdPriceAsync(
        AdDto ad, decimal price, CancellationToken ct = default);
    Task EnqueueAnswerQuestionAsync(
        Guid companyId, AnswerQuestionCommandPayload payload,
        CancellationToken ct = default);
    Task EnqueueSendPostSaleMessageAsync(
        Guid companyId, SendPostSaleMessageCommandPayload payload,
        CancellationToken ct = default);
    Task ProcessCommandsAsync(CancellationToken ct = default);
}
