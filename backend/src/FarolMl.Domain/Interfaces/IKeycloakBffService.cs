namespace FarolMl.Domain.Interfaces;

public interface IKeycloakBffService
{
    Task<BffTokensDto?> RefreshAsync(
        string refreshToken, CancellationToken ct = default);
    Task<bool> RevokeRefreshTokenAsync(
        string refreshToken, CancellationToken ct = default);
    string BuildLogoutUrl(
        string idToken, string postLogoutRedirectUri, string theme);
    Task<LogoutTokenDto?> ValidateLogoutTokenAsync(
        string logoutToken, CancellationToken ct = default);
}
