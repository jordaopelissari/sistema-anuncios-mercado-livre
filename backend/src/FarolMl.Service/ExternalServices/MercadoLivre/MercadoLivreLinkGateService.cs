using Microsoft.Extensions.Configuration;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.ExternalServices.MercadoLivre;

public sealed class MercadoLivreLinkGateService(
    IMlConnectionRepository connections,
    ICacheService cache,
    IConfiguration config) : IMercadoLivreLinkGateService
{
    private bool IsLocal =>
        config.GetValue("MercadoLivre:UseLocalIntegration", true);

    public Task<MlLinkGateDto> GetGateAsync(
        Guid companyId, CancellationToken ct = default)
    {
        if (IsLocal)
            return Task.FromResult(new MlLinkGateDto(true, false, true));
        return cache.GetOrCreateAsync(
            CacheKey(companyId),
            () => LoadGateAsync(companyId, ct),
            TimeSpan.FromMinutes(1),
            ct);
    }

    public Task InvalidateAsync(
        Guid companyId, CancellationToken ct = default) =>
        cache.InvalidateAsync(CacheKey(companyId), ct);

    private static string CacheKey(Guid companyId) =>
        "farolml:ml-link-gate:" + companyId.ToString("N");

    private async Task<MlLinkGateDto> LoadGateAsync(
        Guid companyId, CancellationToken ct)
    {
        var connection = await connections.GetConnectionAsync(companyId, ct);
        if (connection is not { Status: "connected" })
            return new MlLinkGateDto(false, false, false);
        var since = connection.ConnectedAt.AddMinutes(-1);
        var import = await connections.GetLatestImportJobAsync(
            companyId, "import", ct);
        var sync = await connections.GetLatestImportJobAsync(
            companyId, "sync", ct);
        var synced = IsDoneAfter(import, since)
            || IsDoneAfter(sync, since);
        return new MlLinkGateDto(true, !synced, synced);
    }

    private static bool IsDoneAfter(MlImportJobDto? job, DateTime since) =>
        job is { Status: "done" } && job.StartedAt >= since;
}
