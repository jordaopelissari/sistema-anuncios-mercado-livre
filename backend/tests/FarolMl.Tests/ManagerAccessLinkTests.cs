using System.Security.Cryptography;
using System.Text;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;
using FarolMl.Service.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FarolMl.Tests;

public sealed class ManagerAccessLinkTests
{
    private sealed class FakeLinks : IManagerAccessLinkRepository
    {
        public string TokenHash { get; private set; } = "";
        public string CreatedBy { get; private set; } = "";
        public DateTimeOffset ExpiresAt { get; private set; }
        public ManagerAccessSessionDto? Session { get; set; }
        public string ConsumedHash { get; private set; } = "";

        public Task CreateAsync(
            Guid id, Guid companyId, string username, string tokenHash,
            string createdBy, DateTimeOffset createdAt,
            DateTimeOffset expiresAt, CancellationToken ct = default)
        {
            TokenHash = tokenHash;
            CreatedBy = createdBy;
            ExpiresAt = expiresAt;
            return Task.CompletedTask;
        }

        public Task<ManagerAccessSessionDto?> ConsumeAsync(
            string tokenHash, DateTimeOffset now,
            CancellationToken ct = default)
        {
            ConsumedHash = tokenHash;
            return Task.FromResult(Session);
        }
    }

    private sealed class FakeUsers : IUserRepository
    {
        public List<UserPermissionDto> Permissions { get; } = [];

        public Task<IReadOnlyList<UserPermissionDto>> ListPermissionsAsync(
            Guid companyId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<UserPermissionDto>>(Permissions);

        public Task SavePermissionAsync(
            UserPermissionDto permission, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task DeletePermissionAsync(
            Guid companyId, string username,
            CancellationToken ct = default) => Task.CompletedTask;

        public Task CascadeSuperUserAsync(
            Guid companyId, string username,
            CancellationToken ct = default) => Task.CompletedTask;

        public Task SaveConnectionAsync(
            Guid companyId, string username, string connectionMethod,
            string secondFactor, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task<CredentialDto?> GetCredentialAsync(
            string username, CancellationToken ct = default) =>
            Task.FromResult<CredentialDto?>(null);

        public Task SaveCredentialAsync(
            CredentialDto credential, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task RenameCredentialAsync(
            string oldUsername, string newUsername,
            CancellationToken ct = default) => Task.CompletedTask;

        public Task<IReadOnlyList<CredentialRequestDto>> ListRequestsAsync(
            CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<CredentialRequestDto>>([]);

        public Task<Guid> CreateRequestAsync(
            CredentialRequestDto request, CancellationToken ct = default) =>
            Task.FromResult(Guid.CreateVersion7());

        public Task ResolveRequestAsync(
            Guid id, string status, string username,
            CancellationToken ct = default) => Task.CompletedTask;
    }

    private static (ManagerAccessLinkService Service, Guid CompanyId,
        FakeLinks Links, FakeCompanyRepository Companies, FakeUsers Users)
        Setup()
    {
        var companyId = Guid.CreateVersion7();
        var companies = new FakeCompanyRepository();
        companies.Companies[companyId] = new CompanyDto
        {
            Id = companyId,
            Name = "Teste FarolML Integração2",
            SuperUserUsername = "Integracao2@FarolML.com.br",
            SuperUserEmail = "integracao2@farolml.com.br",
            Active = true,
        };
        var users = new FakeUsers();
        users.Permissions.Add(new UserPermissionDto
        {
            CompanyId = companyId,
            Username = "integracao2@farolml.com.br",
            Email = "integracao2@farolml.com.br",
            CanConnectMercadoLivre = true,
        });
        var links = new FakeLinks();
        var service = new ManagerAccessLinkService(
            companies, users, links,
            NullLogger<ManagerAccessLinkService>.Instance);
        return (service, companyId, links, companies, users);
    }

    private static string Hash(string token) =>
        Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(token)))
            .ToLowerInvariant();

    [Fact]
    public async Task CreateStoresOnlyHashAndExpiresInTenMinutes()
    {
        var (service, companyId, links, _, _) = Setup();
        var before = DateTimeOffset.UtcNow;

        var created = await service.CreateAsync(
            companyId, "jordao.admin");

        Assert.True(created.Ok);
        Assert.Equal("integracao2@farolml.com.br", created.Username);
        Assert.Equal(43, created.LinkToken.Length);
        Assert.Equal(Hash(created.LinkToken), links.TokenHash);
        Assert.NotEqual(created.LinkToken, links.TokenHash);
        Assert.Equal("jordao.admin", links.CreatedBy);
        Assert.InRange(
            created.ExpiresAt,
            before.AddMinutes(9), before.AddMinutes(11));
        Assert.Equal(created.ExpiresAt, links.ExpiresAt);
    }

    [Fact]
    public async Task CreateRejectsInactiveCompany()
    {
        var (service, companyId, links, companies, _) = Setup();
        companies.Companies[companyId].Active = false;

        var error = await Assert.ThrowsAsync<AppException>(
            () => service.CreateAsync(companyId, "jordao.admin"));

        Assert.Contains("inativa", error.Message);
        Assert.Equal("", links.TokenHash);
    }

    [Fact]
    public async Task CreateRejectsManagerWithoutPermissionLink()
    {
        var (service, companyId, links, _, users) = Setup();
        users.Permissions.Clear();

        await Assert.ThrowsAsync<AppException>(
            () => service.CreateAsync(companyId, "jordao.admin"));

        Assert.Equal("", links.TokenHash);
    }

    [Fact]
    public async Task ConsumeHashesTokenAndReturnsSession()
    {
        var (service, companyId, links, _, _) = Setup();
        links.Session = new ManagerAccessSessionDto(
            companyId, "integracao2@farolml.com.br",
            "integracao2@farolml.com.br");
        var token = new string('a', 43);

        var session = await service.ConsumeAsync(token);

        Assert.Equal(companyId, session.CompanyId);
        Assert.Equal(Hash(token), links.ConsumedHash);
    }

    [Fact]
    public async Task ConsumeRejectsInvalidOrUsedLink()
    {
        var (service, _, links, _, _) = Setup();
        links.Session = null;

        var error = await Assert.ThrowsAsync<AppException>(
            () => service.ConsumeAsync(new string('b', 43)));

        Assert.Equal("invalid_access_link", error.Code);
        Assert.Equal(401, error.StatusCode);
    }

    [Fact]
    public void SqlConsumesAtomicallyAndStoresOnlyHash()
    {
        var root = RepoRoot();
        var schema = File.ReadAllText(
            Path.Combine(root, "database", "schema.sql"));
        var procedures = File.ReadAllText(
            Path.Combine(root, "database", "procedures.sql"));

        Assert.Contains("CREATE TABLE IF NOT EXISTS manager_access_links", schema);
        Assert.Contains("token_hash text NOT NULL", schema);
        Assert.DoesNotContain("link_token text", schema);
        Assert.Contains("sp_manager_access_link_create", procedures);
        Assert.Contains("SET revoked_at = p_created_at", procedures);
        Assert.Contains("sp_manager_access_link_consume", procedures);
        Assert.Contains("SET consumed_at = p_now", procedures);
        Assert.Contains("l.consumed_at IS NULL", procedures);
        Assert.Contains("l.revoked_at IS NULL", procedures);
        Assert.Contains("l.expires_at > p_now", procedures);
        Assert.Contains("c.active", procedures);
        Assert.Contains("NOT c.super_user_disabled", procedures);
    }

    [Fact]
    public void AccessLinkSessionSkipsKeycloakRefresh()
    {
        var root = RepoRoot();
        var auth = File.ReadAllText(Path.Combine(
            root, "backend", "src", "FarolMl.Api", "Extensions",
            "AuthenticationExtensions.cs"));

        Assert.Contains("SignInAccessLinkAsync", auth);
        Assert.Contains("AccessLinkSessionLifetime", auth);
        Assert.Contains("if (!accessLink && accessExpires", auth);
        Assert.Contains("new Claim(\"store_id\"", auth);
        Assert.Contains("new Claim(\"papel\", \"comum\")", auth);
    }

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null
            && !File.Exists(Path.Combine(
                directory.FullName, "docker-compose.infra.yml")))
            directory = directory.Parent;
        Assert.NotNull(directory);
        return directory.FullName;
    }
}
