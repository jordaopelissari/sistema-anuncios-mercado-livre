using System.Data;

namespace MpIa.Domain;

// ─────────────────────────────────────────────────────────────────────────────
// Repository interfaces. The Repository project implements them; the
// Service project and the Api only see these contracts (never the
// concrete Dapper classes).
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>Opens connections to PostgreSQL.</summary>
public interface IDbConnectionFactory
{
    IDbConnection Create();
}

public interface IAdRepository
{
    Task<Ad?> GetAsync(int id, CancellationToken ct = default);
    Task<(IReadOnlyList<Ad> Ads, AdCounts Counts)> ListAsync(
        string companyId, string stage, string search, string sort,
        int offset, int? limit, CancellationToken ct = default);
    Task<(IReadOnlyList<Ad> Ads, long Total)> GetReportAsync(
        string companyId, string report, string sort,
        int offset, int limit, CancellationToken ct = default);
    Task<(IReadOnlyList<Ad> Ads, long Total)> GetRepublishQueueAsync(
        string companyId, string sort, int offset, int limit,
        CancellationToken ct = default);
    Task<long> CountRepublishAsync(string companyId, CancellationToken ct = default);
    Task<IReadOnlyList<RepublishItem>> RepublishBatchAsync(
        string companyId, IReadOnlyList<int> ids, int version, bool active,
        DateTime now, CancellationToken ct = default);
    Task<IReadOnlyList<PriceAnalysisRow>> GetPriceAnalysisAsync(
        string companyId, CancellationToken ct = default);
    Task<int> CreateAsync(Ad ad, CancellationToken ct = default);
    Task UpdateAsync(Ad ad, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
    Task SetMarketPriceAsync(int id, decimal marketPrice, CancellationToken ct = default);
    Task SetPriceAsync(int id, decimal price, string mlSyncStatus,
        string mlSyncMessage, DateTime now, CancellationToken ct = default);
}

public interface ICompanyRepository
{
    Task<IReadOnlyList<Company>> ListAsync(CancellationToken ct = default);
    Task<Company?> GetAsync(string id, CancellationToken ct = default);
    Task CreateAsync(Company company, CancellationToken ct = default);
    Task UpdateAsync(Company company, CancellationToken ct = default);
    Task SetPlanAsync(string companyId, string plan, DateTime now,
        CancellationToken ct = default);
    /// <summary>Signup guard: the e-mail already belongs to a store.</summary>
    Task<bool> IsSignupEmailTakenAsync(string email,
        CancellationToken ct = default);
    Task DeletePermissionsAsync(string companyId, CancellationToken ct = default);
}

public interface IUserRepository
{
    Task<IReadOnlyList<UserPermission>> ListPermissionsAsync(
        string companyId, CancellationToken ct = default);
    Task SavePermissionAsync(UserPermission permission, CancellationToken ct = default);
    Task CascadeSuperUserAsync(string companyId, string username, CancellationToken ct = default);
    Task SaveConnectionAsync(string companyId, string username,
        string connectionMethod, string secondFactor,
        CancellationToken ct = default);
    Task<Credential?> GetCredentialAsync(string username, CancellationToken ct = default);
    Task SaveCredentialAsync(Credential credential, CancellationToken ct = default);
    Task RenameCredentialAsync(string oldUsername, string newUsername, CancellationToken ct = default);
    Task<IReadOnlyList<CredentialRequest>> ListRequestsAsync(CancellationToken ct = default);
    Task<int> CreateRequestAsync(CredentialRequest request, CancellationToken ct = default);
    Task ResolveRequestAsync(int id, string status, string username, CancellationToken ct = default);
}

public interface ISettingsRepository
{
    Task<Settings?> GetAsync(CancellationToken ct = default);
    Task EnsureAsync(CancellationToken ct = default);
    Task UpdateAsync(Settings settings, CancellationToken ct = default);
}

public interface ICatalogRepository
{
    Task<CatalogItem?> SearchAsync(string mode, string code, CancellationToken ct = default);
}

public interface IFileRepository
{
    Task<StoredFile?> GetAsync(string key, CancellationToken ct = default);
    Task SaveAsync(StoredFile file, CancellationToken ct = default);
}

public interface ISystemRepository
{
    Task<SystemCounts> GetCountsAsync(CancellationToken ct = default);
}

/// <summary>Questions, competition readings, price diagnostics and
/// per-user preferences (Mercado Livre integration MVP).</summary>
public interface IMercadoLivreRepository
{
    Task<IReadOnlyList<SyncAdRow>> ListAdsForSyncAsync(
        string companyId, CancellationToken ct = default);
    Task SetAdMetricsAsync(
        int adId, int visits, int salesCount, CancellationToken ct = default);
    Task UpsertQuestionAsync(
        AdQuestion question, CancellationToken ct = default);
    Task<(IReadOnlyList<QuestionRow> Questions, long Total, long Pending)>
        ListQuestionsAsync(
            string companyId, string status, int offset, int limit,
            CancellationToken ct = default);
    Task<QuestionRow?> GetQuestionAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<QuestionRow>> ListQuestionHistoryAsync(
        string companyId, int adId, string buyerUsername,
        CancellationToken ct = default);
    Task<int> CountQuestionsByAdAsync(int adId, CancellationToken ct = default);
    Task<IReadOnlyDictionary<int, int>> CountQuestionsByCompanyAsync(
        string companyId, CancellationToken ct = default);
    Task<int> CreateAnswerAsync(
        AdQuestionAnswer answer, CancellationToken ct = default);
    Task CreateCompetitionReadingAsync(
        CompetitionReading reading, CancellationToken ct = default);
    Task<IReadOnlyList<CompetitionReading>> ListLatestCompetitionAsync(
        string companyId, CancellationToken ct = default);
    Task ReplacePriceDiagnosticAsync(
        PriceDiagnostic diagnostic, CancellationToken ct = default);
    Task<IReadOnlyList<PriceDiagnostic>> ListPriceDiagnosticsAsync(
        string companyId, CancellationToken ct = default);
    Task<string> GetUserPreferenceAsync(
        string companyId, string username, string key,
        CancellationToken ct = default);
    Task SetUserPreferenceAsync(
        UserPreference preference, CancellationToken ct = default);
    /// <summary>Local/mock demo scenarios (catalog winning/losing, used
    /// ads stuck with visits and questions). Idempotent; only the local
    /// integration calls it.</summary>
    Task SeedLocalDemoAsync(CancellationToken ct = default);
}

/// <summary>Store connection, webhook queue and import jobs
/// (integration real). Refresh token arrives/leaves encrypted.</summary>
public interface IMlConnectionRepository
{
    Task<MlConnection?> GetConnectionAsync(
        string companyId, CancellationToken ct = default);
    Task<MlConnection?> GetConnectionByMlUserAsync(
        long mlUserId, CancellationToken ct = default);
    Task<IReadOnlyList<MlConnection>> ListConnectedAsync(
        CancellationToken ct = default);
    Task UpsertConnectionAsync(
        MlConnection connection, CancellationToken ct = default);
    Task UpdateRefreshTokenAsync(
        string companyId, string refreshTokenEncrypted, DateTime now,
        CancellationToken ct = default);
    Task SetConnectionStatusAsync(
        string companyId, string status, string lastError, DateTime now,
        CancellationToken ct = default);
    Task TouchSyncAsync(
        string companyId, DateTime now, CancellationToken ct = default);
    Task DeleteConnectionAsync(
        string companyId, CancellationToken ct = default);
    /// <summary>True when the event is new; false when the same event
    /// id was already received (ML retries deliveries).</summary>
    Task<bool> InsertWebhookEventAsync(
        MlWebhookEvent webhookEvent, CancellationToken ct = default);
    Task<IReadOnlyList<MlWebhookEvent>> ClaimWebhookEventsAsync(
        int limit, DateTime now, CancellationToken ct = default);
    Task CompleteWebhookEventAsync(
        long id, string companyId, DateTime now,
        CancellationToken ct = default);
    Task FailWebhookEventAsync(
        long id, string error, DateTime nextAttemptAt, bool dead,
        CancellationToken ct = default);
    Task<int> CreateImportJobAsync(
        string companyId, DateTime now, CancellationToken ct = default);
    Task UpdateImportJobAsync(
        MlImportJob job, CancellationToken ct = default);
    Task<MlImportJob?> GetLatestImportJobAsync(
        string companyId, CancellationToken ct = default);
    /// <summary>Idempotent upsert of an imported/synced listing;
    /// returns the local ad id.</summary>
    Task<int> UpsertImportedAdAsync(
        string companyId, MlItemSnapshot item, DateTime now,
        CancellationToken ct = default);
    Task<int> GetAdIdByMlIdAsync(
        string companyId, string mlId, CancellationToken ct = default);
}
