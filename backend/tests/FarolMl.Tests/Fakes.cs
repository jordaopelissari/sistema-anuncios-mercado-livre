using FarolMl.Domain;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Tests;

public sealed class FakeAdRepository : IAdRepository
{
    public Dictionary<Guid, AdDto> Ads { get; } = [];
    public List<Guid> Deleted { get; } = [];
    public List<Guid> PriceSet { get; } = [];

    public Task<AdDto?> GetAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(Ads.GetValueOrDefault(id));

    public Task<(IReadOnlyList<AdDto> Ads, AdCounts Counts)> ListAsync(
        Guid companyId, string stage, string search, string sort,
        int offset, int? limit, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<(IReadOnlyList<AdDto> Ads, long Total)> GetReportAsync(
        Guid companyId, string report, string sort,
        int offset, int limit, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<(IReadOnlyList<AdDto> Ads, long Total)> GetRepublishQueueAsync(
        Guid companyId, string sort, int offset, int limit,
        CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<long> CountRepublishAsync(
        Guid companyId, CancellationToken ct = default) =>
        Task.FromResult(0L);

    public int RepublishVersion { get; private set; }
    public bool RepublishActive { get; private set; }

    public Task<IReadOnlyList<RepublishItem>> RepublishBatchAsync(
        Guid companyId, IReadOnlyList<Guid> ids, int version, bool active,
        DateTime now, CancellationToken ct = default)
    {
        RepublishVersion = version;
        RepublishActive = active;
        return Task.FromResult<IReadOnlyList<RepublishItem>>(
            ids.Select(id => new RepublishItem(id, true, "")).ToList());
    }

    public Task<IReadOnlyList<PriceAnalysisRow>> GetPriceAnalysisAsync(
        Guid companyId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PriceAnalysisRow>>([]);

    public Task<Guid> CreateAsync(AdDto ad, CancellationToken ct = default)
    {
        ad.Id = Guid.CreateVersion7();
        Ads[ad.Id] = ad;
        return Task.FromResult(ad.Id);
    }

    public Task UpdateAsync(AdDto ad, CancellationToken ct = default)
    {
        Ads[ad.Id] = ad;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(
        Guid id, Guid companyId, CancellationToken ct = default)
    {
        if (Ads.TryGetValue(id, out var ad) && ad.CompanyId == companyId)
        {
            Ads.Remove(id);
            Deleted.Add(id);
        }
        return Task.CompletedTask;
    }

    public Task SetMarketPriceAsync(
        Guid id, decimal marketPrice, CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task SetPriceAsync(
        Guid id, Guid companyId, decimal price, string mlSyncStatus,
        string mlSyncMessage, DateTime now, CancellationToken ct = default)
    {
        PriceSet.Add(id);
        return Task.CompletedTask;
    }
}

public sealed class FakeCacheService : ICacheService
{
    public bool IsRedisActive => false;

    public Task<T?> GetAsync<T>(string key, CancellationToken ct = default) =>
        Task.FromResult<T?>(default);

    public Task SetAsync<T>(
        string key, T value, TimeSpan? absoluteExpiration = null,
        CancellationToken ct = default) => Task.CompletedTask;

    public Task<T> GetOrCreateAsync<T>(
        string key, Func<Task<T>> factory,
        TimeSpan? absoluteExpiration = null,
        CancellationToken ct = default) => factory();

    public Task InvalidateAsync(
        string key, CancellationToken ct = default) => Task.CompletedTask;
}

public sealed class FakeLinkGateService : IMercadoLivreLinkGateService
{
    public int Invalidations { get; private set; }

    public Task<MlLinkGateDto> GetGateAsync(
        Guid companyId, CancellationToken ct = default) =>
        Task.FromResult(new MlLinkGateDto(true, false, true));

    public Task InvalidateAsync(
        Guid companyId, CancellationToken ct = default)
    {
        Invalidations++;
        return Task.CompletedTask;
    }
}

public sealed class FakeOutboxService : IMercadoLivreOutboxService
{
    public int Enqueued { get; private set; }

    public Task EnqueuePublishAdAsync(
        AdDto ad, CancellationToken ct = default)
    {
        Enqueued++;
        return Task.CompletedTask;
    }

    public Task EnqueuePauseAdAsync(
        Guid companyId, Guid adId, string mlId,
        CancellationToken ct = default)
    {
        Enqueued++;
        return Task.CompletedTask;
    }

    public Task EnqueueUpdateAdPriceAsync(
        AdDto ad, decimal price, CancellationToken ct = default)
    {
        Enqueued++;
        return Task.CompletedTask;
    }

    public Task EnqueueAnswerQuestionAsync(
        Guid companyId, AnswerQuestionCommandPayload payload,
        CancellationToken ct = default)
    {
        Enqueued++;
        return Task.CompletedTask;
    }

    public List<SendPostSaleMessageCommandPayload> PostSaleEnqueued
    { get; } = [];

    public Task EnqueueSendPostSaleMessageAsync(
        Guid companyId, SendPostSaleMessageCommandPayload payload,
        CancellationToken ct = default)
    {
        Enqueued++;
        PostSaleEnqueued.Add(payload);
        return Task.CompletedTask;
    }

    public Task ProcessCommandsAsync(CancellationToken ct = default) =>
        Task.CompletedTask;
}

public sealed class FakeIntegrationService : IMercadoLivreIntegrationService
{
    public bool IsLocal { get; set; } = true;
    public MlItemSnapshot? Item { get; set; }
    public List<DispatchTodayItemDto> DispatchItems { get; } = [];
    public List<SalesStatusItemDto> SalesStatusItems { get; } = [];
    public int SalesStatusTotalOrders { get; set; }
    public bool SalesStatusTruncated { get; set; }

    public Task<CatalogSheetSearchResultDto> SearchCatalogSheetsAsync(
        Guid companyId, string query, int offset, int limit,
        CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<CompetitionDto> GetCompetitionAsync(
        SyncAdRow ad, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<(int Visits, int SalesCount)> GetAdMetricsAsync(
        SyncAdRow ad, CancellationToken ct = default) =>
        Task.FromResult((0, 0));

    public Task<IReadOnlyList<QuestionRow>> FetchQuestionsAsync(
        Guid companyId, IReadOnlyList<SyncAdRow> ads,
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<QuestionRow>>([]);

    public Task AnswerQuestionAsync(
        Guid companyId, string mlQuestionId, string answerText,
        CancellationToken ct = default) => Task.CompletedTask;

    public Task<decimal?> GetPriceSuggestionAsync(
        SyncAdRow ad, CancellationToken ct = default) =>
        Task.FromResult<decimal?>(null);

    public Task<PublishResult> PublishAdAsync(
        AdDto ad, CancellationToken ct = default) =>
        Task.FromResult(new PublishResult(true, ad.MlId, ""));

    public Task<(decimal Market, int Comparables)> ComparePriceAsync(
        Guid adId, decimal currentPrice, decimal? savedMarketPrice,
        CancellationToken ct = default) =>
        Task.FromResult((currentPrice, 0));

    public Task<PublishResult> PauseAdAsync(
        Guid companyId, string mlId, CancellationToken ct = default) =>
        Task.FromResult(new PublishResult(true, mlId, ""));

    public Task<IReadOnlyList<string>> ListSellerItemIdsAsync(
        Guid companyId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<string>>([]);

    public Task<IReadOnlyList<MlItemSnapshot>> GetItemsAsync(
        Guid companyId, IReadOnlyList<string> mlIds,
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<MlItemSnapshot>>(
            Item is null ? [] : [Item]);

    public Task<MlItemSnapshot?> GetItemAsync(
        Guid companyId, string mlId, CancellationToken ct = default) =>
        Task.FromResult(Item);

    public Task<MlQuestionSnapshot?> GetQuestionAsync(
        Guid companyId, string mlQuestionId,
        CancellationToken ct = default) =>
        Task.FromResult<MlQuestionSnapshot?>(null);

    public Task<IReadOnlyList<DispatchTodayItemDto>> GetDispatchTodayAsync(
        Guid companyId, long mlUserId,
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<DispatchTodayItemDto>>(DispatchItems);

    public List<PostSaleMessageSnapshot> PostSaleMessages { get; } = [];
    public List<PostSaleUnreadSnapshot> PostSaleUnread { get; } = [];
    public List<PostSaleOrderSnapshot> PostSaleOrders { get; } = [];
    public Exception? SendPostSaleError { get; set; }
    public List<(string PackId, long SellerId, long Recipient, string Text)>
        SentPostSale { get; } = [];

    public Task<IReadOnlyList<PostSaleOrderSnapshot>>
        GetRecentOrdersForPostSaleAsync(
            Guid companyId, long mlUserId,
            CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PostSaleOrderSnapshot>>(
            PostSaleOrders);

    public Task<IReadOnlyList<PostSaleUnreadSnapshot>>
        GetUnreadPostSaleAsync(
            Guid companyId, long sellerId,
            CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PostSaleUnreadSnapshot>>(
            PostSaleUnread);

    public Task<IReadOnlyList<PostSaleMessageSnapshot>>
        GetPostSaleMessagesAsync(
            Guid companyId, string packId, long sellerId,
            CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PostSaleMessageSnapshot>>(
            PostSaleMessages);

    public Task<PostSaleMessageSnapshot?> GetPostSaleMessageAsync(
        Guid companyId, string mlMessageId,
        CancellationToken ct = default) =>
        Task.FromResult(PostSaleMessages.FirstOrDefault(
            message => message.MlMessageId == mlMessageId));

    public Task<PostSaleMessageSnapshot> SendPostSaleMessageAsync(
        Guid companyId, string packId, long sellerId,
        long recipientUserId, string text,
        CancellationToken ct = default)
    {
        if (SendPostSaleError is not null)
            throw SendPostSaleError;
        SentPostSale.Add((packId, sellerId, recipientUserId, text));
        return Task.FromResult(new PostSaleMessageSnapshot(
            "ml-sent-1", sellerId, recipientUserId, text, "sent",
            DateTime.UtcNow, packId));
    }
    public Task<SalesStatusFetchDto> GetSalesStatusAsync(
        Guid companyId, long mlUserId, int periodDays,
        CancellationToken ct = default) =>
        Task.FromResult(new SalesStatusFetchDto(
            SalesStatusItems,
            SalesStatusTotalOrders > 0
                ? SalesStatusTotalOrders
                : SalesStatusItems.Select(item => item.OrderId)
                    .Distinct().Count(),
            SalesStatusTruncated));
}

public sealed class FakeConnectionService : IMercadoLivreConnectionService
{
    public bool Connected { get; set; } = true;
    public int Disconnects { get; private set; }

    public Task<MlConnectionStatusDto> GetStatusAsync(
        Guid companyId, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public string BuildAuthorizationUrl(
        Guid companyId, string username, string nonce) => "";

    public Task<Guid> HandleCallbackAsync(
        string code, string state, string expectedNonce,
        CancellationToken ct = default) => Task.FromResult(Guid.Empty);

    public Task DisconnectAsync(
        Guid companyId, CancellationToken ct = default)
    {
        Disconnects++;
        Connected = false;
        return Task.CompletedTask;
    }

    public Task<MlImportStatusDto> StartImportAsync(
        Guid companyId, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<MlImportStatusDto> StartSyncAsync(
        Guid companyId, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task RunImportAsync(
        Guid companyId, Guid jobId, CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task RunNextImportAsync(CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task RefreshTokensAsync(CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task ReceiveWebhookAsync(
        string payload, CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task ProcessWebhookEventsAsync(CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task<bool> IsConnectedAsync(
        Guid companyId, CancellationToken ct = default) =>
        Task.FromResult(Connected);
}

public sealed class FakeSettingsRepository : ISettingsRepository
{
    public SettingsDto Settings { get; } = new();
    public bool Updated { get; private set; }

    public Task<SettingsDto?> GetAsync(CancellationToken ct = default) =>
        Task.FromResult<SettingsDto?>(Settings);

    public Task EnsureAsync(CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task UpdateAsync(
        SettingsDto settings, CancellationToken ct = default)
    {
        Updated = true;
        return Task.CompletedTask;
    }
}

public sealed class FakeCompanyRepository : ICompanyRepository
{
    public Dictionary<Guid, CompanyDto> Companies { get; } = [];

    public Task<IReadOnlyList<CompanyDto>> ListAsync(
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<CompanyDto>>(
            Companies.Values.ToList());

    public Task<CompanyDto?> GetAsync(
        Guid id, CancellationToken ct = default) =>
        Task.FromResult(Companies.GetValueOrDefault(id));

    public Task CreateAsync(
        CompanyDto company, CancellationToken ct = default)
    {
        Companies[company.Id] = company;
        return Task.CompletedTask;
    }

    public Task UpdateAsync(
        CompanyDto company, CancellationToken ct = default)
    {
        Companies[company.Id] = company;
        return Task.CompletedTask;
    }

    public int SettingsUpdates { get; private set; }

    public Task UpdateSettingsAsync(
        CompanyDto company, CancellationToken ct = default)
    {
        SettingsUpdates++;
        Companies[company.Id] = company;
        return Task.CompletedTask;
    }

    public Task SetPlanAsync(
        Guid companyId, string plan, DateTime now,
        CancellationToken ct = default) => Task.CompletedTask;

    public Task<bool> IsSignupEmailTakenAsync(
        string email, CancellationToken ct = default) =>
        Task.FromResult(false);

    public Task DeletePermissionsAsync(
        Guid companyId, CancellationToken ct = default) =>
        Task.CompletedTask;
}

public sealed class FakePermissionService : IPermissionService
{
    public UserPermissionDto? Permission { get; set; }

    public Task<UserPermissionDto?> GetPermissionAsync(
        Guid companyId, string username, CancellationToken ct = default) =>
        Task.FromResult(Permission);

    public Task<bool> CanManagePeopleAsync(
        Guid companyId, string username, bool isPlatformAdmin,
        CancellationToken ct = default) => Task.FromResult(isPlatformAdmin);

    public Task<bool> CanManageMercadoLivreConnectionAsync(
        Guid companyId, string username, bool isPlatformAdmin,
        CancellationToken ct = default) => Task.FromResult(isPlatformAdmin);

    public Task SaveConnectionAsync(
        Guid companyId, string username, string connectionMethod,
        string secondFactor, CancellationToken ct = default) =>
        Task.CompletedTask;
}

public sealed class FakeMlConnectionRepository : IMlConnectionRepository
{
    public MlConnectionDto? Connection { get; set; }
    public List<MlConnectionDto> Connections { get; set; } = [];
    public Dictionary<string, MlImportJobDto> Jobs { get; } = [];
    public List<MlWebhookEventDto> Events { get; } = [];
    public int Imported { get; private set; }

    public Task<MlConnectionDto?> GetConnectionAsync(
        Guid companyId, CancellationToken ct = default) =>
        Task.FromResult(Connection);

    public Task<MlConnectionDto?> GetConnectionByMlUserAsync(
        long mlUserId, CancellationToken ct = default) =>
        Task.FromResult(
            Connection?.MlUserId == mlUserId ? Connection : null);

    public Task<IReadOnlyList<MlConnectionDto>> ListConnectedAsync(
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<MlConnectionDto>>(
            Connections.Count > 0
                ? Connections
                : Connection is null ? [] : [Connection]);

    public Task UpsertConnectionAsync(
        MlConnectionDto connection, CancellationToken ct = default)
    {
        Connection = connection;
        return Task.CompletedTask;
    }

    public Task UpdateRefreshTokenAsync(
        Guid companyId, string refreshTokenEncrypted, DateTime now,
        CancellationToken ct = default) => Task.CompletedTask;

    public Task SetConnectionStatusAsync(
        Guid companyId, string status, string lastError, DateTime now,
        CancellationToken ct = default) => Task.CompletedTask;

    public Task TouchSyncAsync(
        Guid companyId, DateTime now, CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task DeleteConnectionAsync(
        Guid companyId, CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task<bool> InsertWebhookEventAsync(
        MlWebhookEventDto webhookEvent, CancellationToken ct = default)
    {
        Events.Add(webhookEvent);
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<MlWebhookEventDto>> ClaimWebhookEventsAsync(
        int limit, DateTime now, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<MlWebhookEventDto>>(Events);

    public Task CompleteWebhookEventAsync(
        Guid id, Guid? companyId, DateTime now,
        CancellationToken ct = default) => Task.CompletedTask;

    public Task FailWebhookEventAsync(
        Guid id, string error, DateTime nextAttemptAt, bool dead,
        CancellationToken ct = default) => Task.CompletedTask;

    public Task<Guid> CreateImportJobAsync(
        Guid companyId, string kind, DateTime now,
        CancellationToken ct = default) =>
        Task.FromResult(Guid.CreateVersion7());

    public Task UpdateImportJobAsync(
        MlImportJobDto job, CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task<MlImportJobDto?> ClaimNextImportJobAsync(
        DateTime now, CancellationToken ct = default) =>
        Task.FromResult<MlImportJobDto?>(null);

    public Task<MlImportJobDto?> GetLatestImportJobAsync(
        Guid companyId, string kind, CancellationToken ct = default) =>
        Task.FromResult(Jobs.GetValueOrDefault(kind));

    public Task<Guid> UpsertImportedAdAsync(
        Guid companyId, MlItemSnapshot item, DateTime now,
        CancellationToken ct = default)
    {
        Imported++;
        return Task.FromResult(Guid.CreateVersion7());
    }

    public Task<Guid> GetAdIdByMlIdAsync(
        Guid companyId, string mlId, CancellationToken ct = default) =>
        Task.FromResult(Guid.Empty);
}

public sealed class FakeCatalogRepository : ICatalogRepository
{
    public Task<CatalogItemDto?> SearchAsync(
        string mode, string code, CancellationToken ct = default) =>
        Task.FromResult<CatalogItemDto?>(null);
}

public sealed class FakeSyncService : IMercadoLivreSyncService
{
    public Task SyncAllCompaniesAsync(CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task SyncCompanyAsync(
        Guid companyId, CancellationToken ct = default) =>
        Task.CompletedTask;
}

public sealed class FakeMercadoLivreRepository : IMercadoLivreRepository
{
    public Task<IReadOnlyList<SyncAdRow>> ListAdsForSyncAsync(
        Guid companyId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SyncAdRow>>([]);

    public Task SetAdMetricsAsync(
        Guid adId, int visits, int salesCount,
        CancellationToken ct = default) => Task.CompletedTask;

    public Task UpsertQuestionAsync(
        AdQuestionDto question, CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task<(IReadOnlyList<QuestionRow> Questions, long Total, long Pending)>
        ListQuestionsAsync(
            Guid companyId, string status, int offset, int limit,
            CancellationToken ct = default) =>
        Task.FromResult<(IReadOnlyList<QuestionRow>, long, long)>(
            ([], 0, 0));

    public Task<QuestionRow?> GetQuestionAsync(
        Guid id, CancellationToken ct = default) =>
        Task.FromResult<QuestionRow?>(null);

    public Task<IReadOnlyList<QuestionRow>> ListQuestionHistoryAsync(
        Guid companyId, Guid adId, string buyerUsername,
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<QuestionRow>>([]);

    public Task<int> CountQuestionsByAdAsync(
        Guid adId, CancellationToken ct = default) => Task.FromResult(0);

    public Task<IReadOnlyDictionary<Guid, int>> CountQuestionsByCompanyAsync(
        Guid companyId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, int>>(
            new Dictionary<Guid, int>());

    public Task SetQuestionAnswerSyncAsync(
        Guid questionId, string status, string message,
        CancellationToken ct = default) => Task.CompletedTask;

    public Task<Guid> CreateAnswerAsync(
        AdQuestionAnswerDto answer, CancellationToken ct = default) =>
        Task.FromResult(Guid.CreateVersion7());

    public Task CreateCompetitionReadingAsync(
        CompetitionReadingDto reading, CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task<IReadOnlyList<CompetitionReadingDto>> ListLatestCompetitionAsync(
        Guid companyId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<CompetitionReadingDto>>([]);

    public Task ReplacePriceDiagnosticAsync(
        PriceDiagnosticDto diagnostic, CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task<IReadOnlyList<PriceDiagnosticDto>> ListPriceDiagnosticsAsync(
        Guid companyId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PriceDiagnosticDto>>([]);

    public Task<string> GetUserPreferenceAsync(
        Guid companyId, string username, string key,
        CancellationToken ct = default) => Task.FromResult("");

    public Task SetUserPreferenceAsync(
        UserPreferenceDto preference, CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task SeedLocalDemoAsync(CancellationToken ct = default) =>
        Task.CompletedTask;
}

public sealed class FakeCompanyService : ICompanyService
{
    public List<CompanyResponseDto> Companies { get; } = [];

    public Task<IReadOnlyList<CompanyResponseDto>> ListAsync(
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<CompanyResponseDto>>(Companies);

    public Task<CreateCompanyResponseDto> CreateAsync(
        CreateCompanyRequestDto dto, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<BannerDto> GetBannerAsync(
        Guid companyId, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task UpdateBannerAsync(
        Guid companyId, UpdateBannerDto dto,
        CancellationToken ct = default) => Task.CompletedTask;

    public Task UploadLogoAsync(
        Guid companyId, UploadLogoDto dto,
        CancellationToken ct = default) => Task.CompletedTask;

    public Task<ResetManagerPasswordResponseDto> ResetManagerPasswordAsync(
        Guid companyId, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<SaveManagerResponseDto> SaveManagerAsync(
        Guid companyId, string username, string email,
        CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<(int WipedUsers, string GeneratedPassword,
        bool KeycloakProvisioned,
        IReadOnlyList<string> RemovedUsernames)> ReplaceManagerAsync(
        Guid companyId, string newUsername,
        CancellationToken ct = default) =>
        Task.FromResult<(int, string, bool, IReadOnlyList<string>)>(
            (0, "", true, []));

    public Task<IReadOnlyList<string>> SetActiveAsync(
        Guid companyId, bool active, string reason,
        bool removeMercadoLivreLink = false,
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<string>>([]);

    public Task SetPlanAsync(
        Guid companyId, string plan, CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task<string> SetManagerDisabledAsync(
        Guid companyId, bool disabled, CancellationToken ct = default) =>
        Task.FromResult("");

    public Task<string> GenerateNewPasswordAsync(
        string username, Guid companyId, string role,
        CancellationToken ct = default) => Task.FromResult("");
}

public sealed class FakePostSaleRepository : IPostSaleRepository
{
    public Dictionary<Guid, PostSaleConversationDto> Conversations
    { get; } = [];
    public Dictionary<Guid, PostSaleMessageDto> Messages { get; } = [];

    public Task<Guid> UpsertConversationAsync(
        PostSaleConversationDto conversation,
        CancellationToken ct = default)
    {
        var existing = Conversations.Values.FirstOrDefault(c =>
            c.CompanyId == conversation.CompanyId
            && c.PackId == conversation.PackId);
        if (existing is not null)
        {
            Conversations[existing.Id] = conversation with
            {
                Id = existing.Id,
                UnreadCount = existing.UnreadCount,
                LastMessageAt = existing.LastMessageAt,
                LastMessageText = existing.LastMessageText,
                LastMessageDirection = existing.LastMessageDirection,
                RecipientUserId = conversation.RecipientUserId != 0
                    ? conversation.RecipientUserId
                    : existing.RecipientUserId,
            };
            return Task.FromResult(existing.Id);
        }
        var id = conversation.Id == Guid.Empty
            ? Guid.CreateVersion7() : conversation.Id;
        Conversations[id] = conversation with { Id = id };
        return Task.FromResult(id);
    }

    public Task<(IReadOnlyList<PostSaleConversationDto> Conversations,
        long Total, long UnreadTotal)> ListConversationsAsync(
        Guid companyId, string search, string filter, int offset,
        int limit, CancellationToken ct = default)
    {
        var rows = Conversations.Values
            .Where(c => c.CompanyId == companyId)
            .Where(c => filter != "unread" || c.UnreadCount > 0)
            .OrderByDescending(c => c.UnreadCount > 0)
            .ThenByDescending(c => c.LastMessageAt)
            .Skip(offset).Take(limit).ToList();
        return Task.FromResult<(
            IReadOnlyList<PostSaleConversationDto>, long, long)>((
            rows, rows.Count,
            Conversations.Values
                .Where(c => c.CompanyId == companyId)
                .Sum(c => (long)c.UnreadCount)));
    }

    public Task<PostSaleConversationDto?> GetConversationAsync(
        Guid id, CancellationToken ct = default) =>
        Task.FromResult(Conversations.GetValueOrDefault(id));

    public Task<PostSaleConversationDto?> GetConversationByPackAsync(
        Guid companyId, string packId, CancellationToken ct = default) =>
        Task.FromResult(Conversations.Values.FirstOrDefault(c =>
            c.CompanyId == companyId && c.PackId == packId));

    public Task<IReadOnlyList<PostSaleMessageDto>> ListMessagesAsync(
        Guid conversationId, int offset, int limit,
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PostSaleMessageDto>>(
            Messages.Values
                .Where(m => m.ConversationId == conversationId)
                .OrderBy(m => m.MlCreatedAt ?? m.CreatedAt)
                .Skip(offset).Take(limit).ToList());

    public Task<PostSaleMessageDto?> GetMessageAsync(
        Guid id, CancellationToken ct = default) =>
        Task.FromResult(Messages.GetValueOrDefault(id));

    public Task UpsertMlMessageAsync(
        PostSaleMessageDto message, CancellationToken ct = default)
    {
        var existing = Messages.Values.FirstOrDefault(m =>
            m.CompanyId == message.CompanyId
            && m.MlMessageId == message.MlMessageId
            && message.MlMessageId.Length > 0);
        if (existing is not null)
        {
            Messages[existing.Id] = message with { Id = existing.Id };
            return Task.CompletedTask;
        }
        var id = Guid.CreateVersion7();
        Messages[id] = message with { Id = id };
        if (Conversations.TryGetValue(
                message.ConversationId, out var conversation))
            Conversations[conversation.Id] = conversation with
            {
                RecipientUserId = message.Direction != "seller"
                    && message.SenderUserId != 0
                        ? message.SenderUserId
                        : conversation.RecipientUserId,
                UnreadCount = message.Direction != "seller"
                    ? conversation.UnreadCount + 1
                    : conversation.UnreadCount,
                LastMessageAt = message.MlCreatedAt,
                LastMessageText = message.MessageText,
                LastMessageDirection = message.Direction,
            };
        return Task.CompletedTask;
    }

    public Task CreateLocalMessageAsync(
        PostSaleMessageDto message, CancellationToken ct = default)
    {
        Messages[message.Id] = message;
        return Task.CompletedTask;
    }

    public Task SetMessageSyncAsync(
        Guid messageId, string syncStatus, string syncMessage,
        string mlMessageId, DateTime? mlCreatedAt,
        CancellationToken ct = default)
    {
        if (Messages.TryGetValue(messageId, out var message))
            Messages[messageId] = message with
            {
                SyncStatus = syncStatus,
                SyncMessage = syncMessage,
                MlMessageId = mlMessageId.Length > 0
                    ? mlMessageId : message.MlMessageId,
                MlCreatedAt = mlCreatedAt ?? message.MlCreatedAt,
            };
        return Task.CompletedTask;
    }

    public Task MarkConversationReadAsync(
        Guid conversationId, CancellationToken ct = default)
    {
        if (Conversations.TryGetValue(
                conversationId, out var conversation))
            Conversations[conversationId] = conversation with
            {
                UnreadCount = 0,
            };
        return Task.CompletedTask;
    }

    public Task SetConversationUnreadAsync(
        Guid companyId, string packId, int unreadCount,
        CancellationToken ct = default)
    {
        var conversation = Conversations.Values.FirstOrDefault(c =>
            c.CompanyId == companyId && c.PackId == packId);
        if (conversation is not null)
            Conversations[conversation.Id] = conversation with
            {
                UnreadCount = unreadCount,
            };
        return Task.CompletedTask;
    }
}

public sealed class FakePostSaleService : IPostSaleService
{
    public int SyncCompanyCalls { get; private set; }
    public int SyncUnreadCalls { get; private set; }

    public Task<PostSaleConversationsResponseDto> ListAsync(
        Guid companyId, string search, string filter, int offset,
        int limit, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<PostSaleConversationDetailDto> GetAsync(
        Guid conversationId, Guid companyId,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<PostSaleConversationDetailDto> RefreshAsync(
        Guid conversationId, Guid companyId,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<PostSaleMessageDto> SendAsync(
        Guid conversationId, string username,
        SendPostSaleMessageDto dto,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<PostSaleMessageDto> RetryAsync(
        Guid messageId, Guid companyId, string username,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task SyncCompanyAsync(
        Guid companyId, CancellationToken ct = default)
    {
        SyncCompanyCalls++;
        return Task.CompletedTask;
    }

    public Task SyncUnreadAsync(
        Guid companyId, long sellerId, CancellationToken ct = default)
    {
        SyncUnreadCalls++;
        return Task.CompletedTask;
    }
}
