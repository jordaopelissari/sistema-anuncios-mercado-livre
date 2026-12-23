using FarolMl.Domain;
using FarolMl.Service.ExternalServices.MercadoLivre;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace FarolMl.Tests;

public sealed class MercadoLivreLinkGateTests
{
    private static MercadoLivreLinkGateService CreateService(
        FakeMlConnectionRepository connections, bool local = false)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["MercadoLivre:UseLocalIntegration"] =
                    local ? "true" : "false",
            })
            .Build();
        return new MercadoLivreLinkGateService(
            connections, new FakeCacheService(), config);
    }

    private static FakeMlConnectionRepository Connected(
        DateTime connectedAt) => new()
    {
        Connection = new MlConnectionDto
        {
            CompanyId = Guid.CreateVersion7(),
            Status = "connected",
            ConnectedAt = connectedAt,
        },
    };

    [Fact]
    public async Task WithoutConnectionGateBlocks()
    {
        var gate = await CreateService(new FakeMlConnectionRepository())
            .GetGateAsync(Guid.CreateVersion7());

        Assert.False(gate.Linked);
        Assert.False(gate.SyncRequired);
        Assert.False(gate.Passed);
    }

    [Fact]
    public async Task ConnectedWithoutInitialSyncRequiresSync()
    {
        var connections = Connected(DateTime.UtcNow);
        connections.Jobs["import"] = new MlImportJobDto
        {
            Kind = "import",
            Status = "running",
            StartedAt = DateTime.UtcNow,
        };

        var gate = await CreateService(connections)
            .GetGateAsync(Guid.CreateVersion7());

        Assert.True(gate.Linked);
        Assert.True(gate.SyncRequired);
        Assert.False(gate.Passed);
    }

    [Fact]
    public async Task FailedInitialSyncKeepsGateClosed()
    {
        var connections = Connected(DateTime.UtcNow.AddMinutes(-10));
        connections.Jobs["import"] = new MlImportJobDto
        {
            Kind = "import",
            Status = "error",
            StartedAt = DateTime.UtcNow.AddMinutes(-9),
            FinishedAt = DateTime.UtcNow.AddMinutes(-8),
        };

        var gate = await CreateService(connections)
            .GetGateAsync(Guid.CreateVersion7());

        Assert.True(gate.SyncRequired);
        Assert.False(gate.Passed);
    }

    [Fact]
    public async Task DoneImportAfterLinkOpensGate()
    {
        var connections = Connected(DateTime.UtcNow.AddMinutes(-10));
        connections.Jobs["import"] = new MlImportJobDto
        {
            Kind = "import",
            Status = "done",
            StartedAt = DateTime.UtcNow.AddMinutes(-9),
            FinishedAt = DateTime.UtcNow.AddMinutes(-8),
        };

        var gate = await CreateService(connections)
            .GetGateAsync(Guid.CreateVersion7());

        Assert.True(gate.Linked);
        Assert.False(gate.SyncRequired);
        Assert.True(gate.Passed);
    }

    [Fact]
    public async Task DoneSyncAfterFailedImportOpensGate()
    {
        var connections = Connected(DateTime.UtcNow.AddMinutes(-30));
        connections.Jobs["import"] = new MlImportJobDto
        {
            Kind = "import",
            Status = "error",
            StartedAt = DateTime.UtcNow.AddMinutes(-29),
            FinishedAt = DateTime.UtcNow.AddMinutes(-28),
        };
        connections.Jobs["sync"] = new MlImportJobDto
        {
            Kind = "sync",
            Status = "done",
            StartedAt = DateTime.UtcNow.AddMinutes(-5),
            FinishedAt = DateTime.UtcNow.AddMinutes(-4),
        };

        var gate = await CreateService(connections)
            .GetGateAsync(Guid.CreateVersion7());

        Assert.True(gate.Passed);
    }

    [Fact]
    public async Task SyncFromBeforeReconnectDoesNotOpenGate()
    {
        var connections = Connected(DateTime.UtcNow);
        connections.Jobs["import"] = new MlImportJobDto
        {
            Kind = "import",
            Status = "done",
            StartedAt = DateTime.UtcNow.AddDays(-2),
            FinishedAt = DateTime.UtcNow.AddDays(-2),
        };

        var gate = await CreateService(connections)
            .GetGateAsync(Guid.CreateVersion7());

        Assert.True(gate.SyncRequired);
        Assert.False(gate.Passed);
    }

    [Fact]
    public async Task NeedsReconnectBlocksAsUnlinked()
    {
        var connections = Connected(DateTime.UtcNow.AddDays(-1));
        connections.Connection!.Status = "needs_reconnect";

        var gate = await CreateService(connections)
            .GetGateAsync(Guid.CreateVersion7());

        Assert.False(gate.Linked);
        Assert.False(gate.Passed);
    }

    [Fact]
    public async Task LocalIntegrationBypassesGate()
    {
        var gate = await CreateService(
                new FakeMlConnectionRepository(), local: true)
            .GetGateAsync(Guid.CreateVersion7());

        Assert.True(gate.Passed);
    }
}
