namespace FarolMl.Domain.Interfaces;

public interface ISeedService
{
    bool MockEnabled { get; }
    Task SeedAsync(CancellationToken ct = default);
}
