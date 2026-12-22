using AutoMapper;
using FarolMl.Domain;
using FarolMl.Domain.Enums;
using FarolMl.Domain.Interfaces;
using FarolMl.Domain.Profiles;
using FarolMl.Service.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FarolMl.Tests;

public sealed class AdminCreateCompanyTests
{
    private sealed class FakeSignupRepository : ISignupRepository
    {
        public CompanyDto? Company { get; private set; }
        public UserPermissionDto? Permission { get; private set; }

        public Task<bool> CreateCompanyAsync(
            CompanyDto company, UserPermissionDto permission,
            string passwordHash, DateTime now,
            CancellationToken ct = default)
        {
            Company = company;
            Permission = permission;
            return Task.FromResult(true);
        }
    }

    private sealed class FakeKeycloak : IKeycloakProvisioningService
    {
        public KeycloakProvisioningStatus Status { get; set; } =
            KeycloakProvisioningStatus.Created;
        public string[] RequiredActions { get; private set; } = [];
        public Guid CompanyId { get; private set; }

        public Task<KeycloakProvisioningStatus> CreateUserAsync(
            string username, string email, string password, string role,
            Guid companyId, CancellationToken ct = default,
            string displayName = "", string[]? requiredActions = null)
        {
            RequiredActions = requiredActions ?? [];
            CompanyId = companyId;
            return Task.FromResult(Status);
        }

        public Task<bool> UpdatePasswordAsync(
            string username, string newPassword,
            CancellationToken ct = default) => Task.FromResult(true);

        public Task<bool> RevokeUserSessionsAsync(
            string username, CancellationToken ct = default) =>
            Task.FromResult(true);

        public Task<bool> SetUserEnabledAsync(
            string username, bool enabled,
            CancellationToken ct = default) => Task.FromResult(true);

        public Task<bool> AddRequiredActionAsync(
            string username, string action,
            CancellationToken ct = default) => Task.FromResult(true);

        public Task<bool> SetSecondFactorAsync(
            string username, bool totpEnabled,
            CancellationToken ct = default) => Task.FromResult(true);
    }

    private sealed class FakeUserRepository : IUserRepository
    {
        public Task<IReadOnlyList<UserPermissionDto>> ListPermissionsAsync(
            Guid companyId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<UserPermissionDto>>([]);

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

    private sealed class FakeFileRepository : IFileRepository
    {
        public Task<StoredFileDto?> GetAsync(
            Guid key, CancellationToken ct = default) =>
            Task.FromResult<StoredFileDto?>(null);

        public Task SaveAsync(
            StoredFileDto file, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task SetExternalUrlAsync(
            Guid key, string externalUrl,
            CancellationToken ct = default) => Task.CompletedTask;
    }

    private static CompanyService Service(
        FakeSignupRepository signup, FakeKeycloak keycloak) => new(
        new FakeCompanyRepository(), new FakeUserRepository(),
        new FakeFileRepository(),
        new MapperConfiguration(
            cfg => cfg.AddProfile<DtoMappingProfile>(),
            NullLoggerFactory.Instance).CreateMapper(),
        new ConfigurationBuilder().Build(), keycloak, signup,
        new FakeCacheService());

    private static CreateCompanyRequestDto Request() => new()
    {
        CompanyName = "FarolML Integração Teste",
        OwnerName = "Jordao Teste",
        Email = "Jordao@ASD.com",
        Plan = "complete",
    };

    [Fact]
    public async Task AdminCreatesCompanyWithPlanAndConnectionPermission()
    {
        var signup = new FakeSignupRepository();
        var keycloak = new FakeKeycloak();

        var created = await Service(signup, keycloak).CreateAsync(Request());

        Assert.True(created.Ok);
        Assert.Equal("complete", created.Plan);
        Assert.Equal("jordao@asd.com", created.Username);
        Assert.Equal(16, created.GeneratedPassword.Length);
        Assert.Equal(created.CompanyId, signup.Company?.Id);
        Assert.Equal(created.CompanyId, keycloak.CompanyId);
        Assert.Contains("UPDATE_PASSWORD", keycloak.RequiredActions);
        Assert.True(signup.Permission?.CanConnectMercadoLivre);
        Assert.True(signup.Permission?.CanUseAiPhoto);
    }

    [Fact]
    public async Task ProvisioningFailureCreatesNoCompany()
    {
        var signup = new FakeSignupRepository();
        var keycloak = new FakeKeycloak
        {
            Status = KeycloakProvisioningStatus.Failed,
        };

        var error = await Assert.ThrowsAsync<AppException>(
            () => Service(signup, keycloak).CreateAsync(Request()));

        Assert.Equal(503, error.StatusCode);
        Assert.Null(signup.Company);
    }

    [Fact]
    public async Task InvalidPlanIsRejectedBeforeProvisioning()
    {
        var signup = new FakeSignupRepository();
        var keycloak = new FakeKeycloak();
        var request = Request();
        request.Plan = "premium";

        await Assert.ThrowsAsync<AppException>(
            () => Service(signup, keycloak).CreateAsync(request));

        Assert.Null(signup.Company);
        Assert.Equal(Guid.Empty, keycloak.CompanyId);
    }
}
