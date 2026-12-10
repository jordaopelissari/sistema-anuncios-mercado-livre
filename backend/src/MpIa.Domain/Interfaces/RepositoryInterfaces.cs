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
    Task UpdateAsync(Company company, CancellationToken ct = default);
    Task DeletePermissionsAsync(string companyId, CancellationToken ct = default);
}

public interface IUserRepository
{
    Task<IReadOnlyList<UserPermission>> ListPermissionsAsync(
        string companyId, CancellationToken ct = default);
    Task SavePermissionAsync(UserPermission permission, CancellationToken ct = default);
    Task CascadeSuperUserAsync(string companyId, string username, CancellationToken ct = default);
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
