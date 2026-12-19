namespace FarolMl.Domain.Interfaces;

public interface ITurnstileValidator
{
    bool Enabled { get; }
    Task<bool> ValidateAsync(
        string token, string remoteIp, CancellationToken ct = default);
}
