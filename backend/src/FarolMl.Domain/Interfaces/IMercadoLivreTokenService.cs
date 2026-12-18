namespace FarolMl.Domain.Interfaces;

public interface IMercadoLivreTokenService
{
    string ClientId { get; }
    string ClientSecret { get; }
    string RedirectUri { get; }
    string ApiBaseUrl { get; }
    string AuthBaseUrl { get; }
    void EnsureConfigured();
    Task<(string AccessToken, string RefreshToken, int ExpiresIn,
        string Scope, long UserId)> RequestTokenAsync(
        Dictionary<string, string> form, CancellationToken ct = default);
    Task<string> GetSellerTokenAsync(
        string companyId, CancellationToken ct = default);
    void Invalidate(string companyId);
}
