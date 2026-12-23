using System.Text.Json;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;
using FarolMl.Service.ExternalServices.MercadoLivre;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FarolMl.Tests;

public sealed class PublishRealGuardTests
{
    private sealed class FakeOutboxRepository : IMlOutboxRepository
    {
        public List<MlOutboxCommandDto> Commands { get; } = [];
        public List<string> Failures { get; } = [];
        public int Completed { get; private set; }

        public Task<bool> InsertCommandAsync(
            MlOutboxCommandDto command, CancellationToken ct = default)
        {
            Commands.Add(command);
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<MlOutboxCommandDto>> ClaimCommandsAsync(
            int limit, DateTime now, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<MlOutboxCommandDto>>(Commands);

        public Task<IReadOnlyList<OutboxCommandStatusDto>>
            ListRecentAsync(
                int limit, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<OutboxCommandStatusDto>>([]);

        public Task CompleteCommandAsync(
            Guid id, DateTime now, CancellationToken ct = default)
        {
            Completed++;
            return Task.CompletedTask;
        }

        public Task FailCommandAsync(
            Guid id, string error, DateTime nextAttemptAt, bool dead,
            CancellationToken ct = default)
        {
            Failures.Add(error);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task LocalIntegrationWithConnectedSellerNeverPublishesFake()
    {
        var companyId = Guid.CreateVersion7();
        var ad = new AdDto
        {
            Id = Guid.CreateVersion7(),
            CompanyId = companyId,
            Title = "Produto caro de teste",
            Price = 9999m,
            Stock = 2,
            Stage = "publicado",
            MlSyncStatus = "pendente",
        };
        var ads = new FakeAdRepository();
        ads.Ads[ad.Id] = ad;
        var outboxRepository = new FakeOutboxRepository();
        outboxRepository.Commands.Add(new MlOutboxCommandDto
        {
            Id = Guid.CreateVersion7(),
            CompanyId = companyId,
            AggregateType = "ad",
            AggregateId = ad.Id,
            CommandType = "publish_ad",
            IdempotencyKey = "publish_ad:test",
            Payload = JsonSerializer.Serialize(
                new PublishAdCommandPayload(ad)),
            Status = "pending",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            NextAttemptAt = DateTime.UtcNow,
        });
        var connections = new FakeMlConnectionRepository
        {
            Connection = new MlConnectionDto
            {
                CompanyId = companyId,
                Status = "connected",
            },
        };
        var service = new MercadoLivreOutboxService(
            outboxRepository,
            ads,
            new FakeMercadoLivreRepository(),
            new FakePostSaleRepository(),
            new FakeIntegrationService { IsLocal = true },
            connections,
            new ConfigurationBuilder().Build(),
            NullLogger<MercadoLivreOutboxService>.Instance);

        await service.ProcessCommandsAsync();

        Assert.Equal(0, outboxRepository.Completed);
        Assert.Single(outboxRepository.Failures);
        Assert.Contains(
            "MERCADOLIVRE_USE_LOCAL=false",
            outboxRepository.Failures[0]);
        Assert.Equal("", ad.MlId);
        Assert.NotEqual("sincronizado", ad.MlSyncStatus);
    }
}
