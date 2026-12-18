namespace FarolMl.Domain.Interfaces;

public interface IMercadoLivreRateLimiter
{
    Task<T> ExecuteAsync<T>(
        string companyId,
        Func<CancellationToken, Task<T>> operation,
        CancellationToken ct = default);

    Task ExecuteAsync(
        string companyId,
        Func<CancellationToken, Task> operation,
        CancellationToken ct = default);
}
