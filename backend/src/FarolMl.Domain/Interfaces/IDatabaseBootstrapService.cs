namespace FarolMl.Domain.Interfaces;

public interface IDatabaseBootstrapService
{
    Task ExecuteAsync(CancellationToken ct = default);
}
