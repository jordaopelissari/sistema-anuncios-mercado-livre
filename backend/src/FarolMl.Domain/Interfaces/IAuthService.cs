namespace FarolMl.Domain.Interfaces;

public interface IAuthService
{
    Task<LegacyLoginResponseDto?> LegacyLoginAsync(
        string username, string password, CancellationToken ct = default);
}
