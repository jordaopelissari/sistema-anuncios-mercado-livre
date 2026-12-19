using Microsoft.Extensions.Configuration;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.Services;

public sealed class AuthService(
    IUserRepository users,
    ITokenService tokens,
    IConfiguration config) : IAuthService
{
    public async Task<LegacyLoginResponseDto?> LegacyLoginAsync(
        string username, string password, CancellationToken ct = default)
    {
        if (!config.GetValue("Auth:LegacyLogin:Enabled", false)
            || string.IsNullOrWhiteSpace(config["Auth:DevSigningKey"]))
            return null;
        var normalized = username.Trim().ToLowerInvariant();
        var credential = await users.GetCredentialAsync(normalized, ct);
        if (credential is null
            || !PasswordService.Verify(password, credential.PasswordHash))
            return new LegacyLoginResponseDto(false, "", "", "");
        return new LegacyLoginResponseDto(
            true, normalized, credential.Role,
            tokens.Issue(normalized, credential.Role));
    }
}
