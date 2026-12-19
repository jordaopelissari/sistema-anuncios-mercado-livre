namespace FarolMl.Domain.Interfaces;

public interface IMercadoLivreRateLimiter
{
    Task<T> ExecuteAsync<T>(
        Guid companyId,
        Func<CancellationToken, Task<T>> operation,
        CancellationToken ct = default);

    Task ExecuteAsync(
        Guid companyId,
        Func<CancellationToken, Task> operation,
        CancellationToken ct = default);
}
