namespace FarolMl.Domain.Interfaces;

public interface ISystemService
{
    IntegrationDto GetIntegration();
    Task<StatusResponseDto> GetStatusAsync(CancellationToken ct = default);
    Task<CountsDto> GetCountsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<OutboxCommandStatusDto>> GetOutboxAsync(
        CancellationToken ct = default);
    Task<(int Companies, int Users, int Ads)> SeedPlatformAsync(CancellationToken ct = default);
}
