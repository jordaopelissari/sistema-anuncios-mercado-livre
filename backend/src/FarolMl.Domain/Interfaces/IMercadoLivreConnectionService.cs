namespace FarolMl.Domain.Interfaces;

public interface IMercadoLivreConnectionService
{
    Task<MlConnectionStatusDto> GetStatusAsync(
        string companyId, CancellationToken ct = default);

    string BuildAuthorizationUrl(string companyId, string username);

    Task<string> HandleCallbackAsync(
        string code, string state, CancellationToken ct = default);
    Task DisconnectAsync(string companyId, CancellationToken ct = default);

    Task<MlImportStatusDto> StartImportAsync(
        string companyId, CancellationToken ct = default);
    Task RunImportAsync(
        string companyId, int jobId, CancellationToken ct = default);

    Task RunNextImportAsync(CancellationToken ct = default);
    Task RefreshTokensAsync(CancellationToken ct = default);
    Task ReceiveWebhookAsync(string payload, CancellationToken ct = default);

    Task ProcessWebhookEventsAsync(CancellationToken ct = default);

    Task<bool> IsConnectedAsync(
        string companyId, CancellationToken ct = default);
}
