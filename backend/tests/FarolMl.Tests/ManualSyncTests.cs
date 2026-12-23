using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;
using FarolMl.Service.ExternalServices.MercadoLivre;
using Xunit;

namespace FarolMl.Tests;

public sealed class ManualSyncTests
{
    private static readonly Guid CompanyId = Guid.CreateVersion7();

    [Fact]
    public async Task StartSyncQueuesSyncJobForConnectedStore()
    {
        var repo = new FakeConnectionRepository();
        var service = CreateService(repo, new FakeSyncService());

        var result = await service.StartSyncAsync(CompanyId);

        Assert.Equal("sync", result.Kind);
        Assert.Equal("queued", result.Status);
        Assert.Single(repo.Jobs);
    }

    [Fact]
    public async Task StartSyncReturnsActiveJobWithoutQueueingAnother()
    {
        var repo = new FakeConnectionRepository();
        repo.Jobs.Add(new MlImportJobDto
        {
            Id = Guid.CreateVersion7(),
            CompanyId = CompanyId,
            Kind = "sync",
            Status = "running",
            StartedAt = DateTime.UtcNow,
        });
        var service = CreateService(repo, new FakeSyncService());

        var result = await service.StartSyncAsync(CompanyId);

        Assert.Equal("running", result.Status);
        Assert.Single(repo.Jobs);
    }

    [Fact]
    public async Task StartSyncEnforcesCooldown()
    {
        var repo = new FakeConnectionRepository();
        repo.Jobs.Add(new MlImportJobDto
        {
            Id = Guid.CreateVersion7(),
            CompanyId = CompanyId,
            Kind = "sync",
            Status = "done",
            StartedAt = DateTime.UtcNow.AddMinutes(-2),
            FinishedAt = DateTime.UtcNow.AddMinutes(-1),
        });
        var service = CreateService(repo, new FakeSyncService());

        var error = await Assert.ThrowsAsync<AppException>(
            () => service.StartSyncAsync(CompanyId));

        Assert.Contains("Sincronização feita há pouco", error.Message);
        Assert.Single(repo.Jobs);
    }

    [Fact]
    public async Task StartSyncRejectsDisconnectedStore()
    {
        var repo = new FakeConnectionRepository { Connected = false };
        var service = CreateService(repo, new FakeSyncService());

        var error = await Assert.ThrowsAsync<AppException>(
            () => service.StartSyncAsync(CompanyId));

        Assert.Contains("não conectada", error.Message);
    }

    [Fact]
    public async Task WorkerRunsQueuedSyncAndRefreshesCompany()
    {
        var repo = new FakeConnectionRepository();
        var sync = new FakeSyncService();
        var service = CreateService(repo, sync);
        await service.StartSyncAsync(CompanyId);

        await service.RunNextImportAsync();

        Assert.Equal(1, sync.Calls);
        Assert.Equal(1, repo.Upserts);
        var job = Assert.Single(repo.Jobs);
        Assert.Equal("done", job.Status);
        Assert.Contains("sincronizado", job.Message);
    }

    private static MercadoLivreConnectionService CreateService(
        FakeConnectionRepository repo, FakeSyncService sync)
    {
        Environment.SetEnvironmentVariable(
            "MercadoLivre__UseLocalIntegration", "false");
        Environment.SetEnvironmentVariable(
            "MercadoLivre__ManualSyncCooldownMinutes", "5");
        var config = new ConfigurationBuilder()
            .AddEnvironmentVariables()
            .Build();
        return new MercadoLivreConnectionService(
            repo,
            Stub<IMercadoLivreRepository>(),
            new FakeIntegrationService(),
            sync,
            new FakePostSaleService(),
            Stub<IMercadoLivreTokenService>(),
            Stub<IMercadoLivreTokenCrypto>(),
            Stub<IHttpClientFactory>(),
            new FakeLinkGateService(),
            config,
            NullLogger<MercadoLivreConnectionService>.Instance);
    }

    private static T Stub<T>() where T : class =>
        DispatchProxy.Create<T, StubProxy>();

    private class StubProxy : DispatchProxy
    {
        protected override object? Invoke(
            MethodInfo? targetMethod, object?[]? args)
        {
            var type = targetMethod!.ReturnType;
            if (type == typeof(void)) return null;
            if (type == typeof(Task)) return Task.CompletedTask;
            if (type.IsGenericType
                && type.GetGenericTypeDefinition() == typeof(Task<>))
                return Activator.CreateInstance(
                    typeof(TaskCompletionSource<>)
                        .MakeGenericType(type.GetGenericArguments()[0]))
                    is { } source
                    ? source.GetType().GetProperty("Task")!.GetValue(source)
                    : null;
            return type.IsValueType ? Activator.CreateInstance(type) : null;
        }
    }

    private sealed class FakeSyncService : IMercadoLivreSyncService
    {
        public int Calls { get; private set; }

        public Task SyncAllCompaniesAsync(CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task SyncCompanyAsync(
            Guid companyId, CancellationToken ct = default)
        {
            Calls++;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeIntegrationService
        : IMercadoLivreIntegrationService
    {
        public bool IsLocal => false;

        public Task<IReadOnlyList<string>> ListSellerItemIdsAsync(
            Guid companyId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<string>>(["MLB1"]);

        public Task<IReadOnlyList<MlItemSnapshot>> GetItemsAsync(
            Guid companyId, IReadOnlyList<string> mlIds,
            CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<MlItemSnapshot>>(
                [new MlItemSnapshot("MLB1", "Produto", 10m, 1, "",
                    "new", "", false, "published", 0, DateTime.UtcNow)]);

        public Task<CatalogSheetSearchResultDto> SearchCatalogSheetsAsync(
            Guid companyId, string query, int offset, int limit,
            CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<CompetitionDto> GetCompetitionAsync(
            SyncAdRow ad, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<(int Visits, int SalesCount)> GetAdMetricsAsync(
            SyncAdRow ad, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<IReadOnlyList<QuestionRow>> FetchQuestionsAsync(
            Guid companyId, IReadOnlyList<SyncAdRow> ads,
            CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task AnswerQuestionAsync(
            Guid companyId, string mlQuestionId, string answerText,
            CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<decimal?> GetPriceSuggestionAsync(
            SyncAdRow ad, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<PublishResult> PublishAdAsync(
            AdDto ad, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<(decimal Market, int Comparables)> ComparePriceAsync(
            Guid adId, decimal currentPrice, decimal? savedMarketPrice,
            CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<PublishResult> PauseAdAsync(
            Guid companyId, string mlId, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<MlItemSnapshot?> GetItemAsync(
            Guid companyId, string mlId, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<MlQuestionSnapshot?> GetQuestionAsync(
            Guid companyId, string mlQuestionId,
            CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<IReadOnlyList<DispatchTodayItemDto>>
            GetDispatchTodayAsync(
                Guid companyId, long mlUserId,
                CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<DispatchTodayItemDto>>([]);
        public Task<IReadOnlyList<PostSaleOrderSnapshot>>
            GetRecentOrdersForPostSaleAsync(
                Guid companyId, long mlUserId,
                CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PostSaleOrderSnapshot>>([]);

        public Task<IReadOnlyList<PostSaleUnreadSnapshot>>
            GetUnreadPostSaleAsync(
                Guid companyId, long sellerId,
                CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PostSaleUnreadSnapshot>>([]);

        public Task<IReadOnlyList<PostSaleMessageSnapshot>>
            GetPostSaleMessagesAsync(
                Guid companyId, string packId, long sellerId,
                CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PostSaleMessageSnapshot>>([]);

        public Task<PostSaleMessageSnapshot?> GetPostSaleMessageAsync(
            Guid companyId, string mlMessageId,
            CancellationToken ct = default) =>
            Task.FromResult<PostSaleMessageSnapshot?>(null);

        public Task<PostSaleMessageSnapshot> SendPostSaleMessageAsync(
            Guid companyId, string packId, long sellerId,
            long recipientUserId, string text,
            CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<SalesStatusFetchDto> GetSalesStatusAsync(
            Guid companyId, long mlUserId, int periodDays,
            CancellationToken ct = default) =>
            Task.FromResult(new SalesStatusFetchDto([], 0, false));
    }

    private sealed class FakeConnectionRepository : IMlConnectionRepository
    {
        public bool Connected { get; set; } = true;
        public List<MlImportJobDto> Jobs { get; } = [];
        public int Upserts { get; private set; }

        public Task<MlConnectionDto?> GetConnectionAsync(
            Guid companyId, CancellationToken ct = default) =>
            Task.FromResult<MlConnectionDto?>(Connected
                ? new MlConnectionDto
                {
                    CompanyId = companyId,
                    Status = "connected",
                }
                : null);

        public Task<Guid> CreateImportJobAsync(
            Guid companyId, string kind, DateTime now,
            CancellationToken ct = default)
        {
            var job = new MlImportJobDto
            {
                Id = Guid.CreateVersion7(),
                CompanyId = companyId,
                Kind = kind,
                Status = "queued",
                StartedAt = now,
            };
            Jobs.Add(job);
            return Task.FromResult(job.Id);
        }

        public Task UpdateImportJobAsync(
            MlImportJobDto job, CancellationToken ct = default)
        {
            var existing = Jobs.First(j => j.Id == job.Id);
            existing.Status = job.Status;
            existing.TotalItems = job.TotalItems;
            existing.ImportedItems = job.ImportedItems;
            existing.Message = job.Message;
            existing.FinishedAt = job.FinishedAt;
            return Task.CompletedTask;
        }

        public Task<MlImportJobDto?> ClaimNextImportJobAsync(
            DateTime now, CancellationToken ct = default)
        {
            var job = Jobs.FirstOrDefault(j => j.Status == "queued");
            if (job is not null) job.Status = "running";
            return Task.FromResult(job);
        }

        public Task<MlImportJobDto?> GetLatestImportJobAsync(
            Guid companyId, string kind, CancellationToken ct = default) =>
            Task.FromResult(Jobs
                .Where(j => j.CompanyId == companyId && j.Kind == kind)
                .OrderByDescending(j => j.StartedAt)
                .FirstOrDefault());

        public Task<Guid> UpsertImportedAdAsync(
            Guid companyId, MlItemSnapshot item, DateTime now,
            CancellationToken ct = default)
        {
            Upserts++;
            return Task.FromResult(Guid.CreateVersion7());
        }

        public Task TouchSyncAsync(
            Guid companyId, DateTime now, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task<MlConnectionDto?> GetConnectionByMlUserAsync(
            long mlUserId, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<IReadOnlyList<MlConnectionDto>> ListConnectedAsync(
            CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task UpsertConnectionAsync(
            MlConnectionDto connection, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task UpdateRefreshTokenAsync(
            Guid companyId, string refreshTokenEncrypted, DateTime now,
            CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task SetConnectionStatusAsync(
            Guid companyId, string status, string lastError, DateTime now,
            CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task DeleteConnectionAsync(
            Guid companyId, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<bool> InsertWebhookEventAsync(
            MlWebhookEventDto webhookEvent, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<IReadOnlyList<MlWebhookEventDto>>
            ClaimWebhookEventsAsync(
                int limit, DateTime now, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task CompleteWebhookEventAsync(
            Guid id, Guid? companyId, DateTime now,
            CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task FailWebhookEventAsync(
            Guid id, string error, DateTime nextAttemptAt, bool dead,
            CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<Guid> GetAdIdByMlIdAsync(
            Guid companyId, string mlId, CancellationToken ct = default) =>
            throw new NotImplementedException();
    }
}
