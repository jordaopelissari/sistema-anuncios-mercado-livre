namespace FarolMl.Domain.Interfaces;

public interface IMercadoLivreConnectionService
{
    Task<MlConnectionStatusDto> GetStatusAsync(
        Guid companyId, CancellationToken ct = default);

    string BuildAuthorizationUrl(
        Guid companyId, string username, string nonce);

    Task<Guid> HandleCallbackAsync(
        string code, string state, string expectedNonce,
        CancellationToken ct = default);
    Task DisconnectAsync(Guid companyId, CancellationToken ct = default);

    Task<MlImportStatusDto> StartImportAsync(
        Guid companyId, CancellationToken ct = default);
    Task<MlImportStatusDto> StartSyncAsync(
        Guid companyId, CancellationToken ct = default);
    Task RunImportAsync(
        Guid companyId, Guid jobId, CancellationToken ct = default);

    Task RunNextImportAsync(CancellationToken ct = default);
    Task RefreshTokensAsync(CancellationToken ct = default);
    Task ReceiveWebhookAsync(string payload, CancellationToken ct = default);

    Task ProcessWebhookEventsAsync(CancellationToken ct = default);

    Task<bool> IsConnectedAsync(
        Guid companyId, CancellationToken ct = default);
}
