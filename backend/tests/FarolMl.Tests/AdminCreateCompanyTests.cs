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
        public string CreatedPassword { get; private set; } = "";
        public bool UpdateSucceeds { get; set; } = true;
        public string UpdatedUsername { get; private set; } = "";
        public string UpdatedPassword { get; private set; } = "";
        public bool UpdatedTemporary { get; private set; }
        public string RevokedUsername { get; private set; } = "";

        public Task<KeycloakProvisioningStatus> CreateUserAsync(
            string username, string email, string password, string role,
            Guid companyId, CancellationToken ct = default,
            string displayName = "", string[]? requiredActions = null)
        {
            RequiredActions = requiredActions ?? [];
            CompanyId = companyId;
            CreatedPassword = password;
            return Task.FromResult(Status);
        }

        public Task<KeycloakProvisioningStatus>
            CreateUserWithPasswordSetupEmailAsync(
                string username, string email, string role,
                Guid companyId, CancellationToken ct = default,
                string displayName = "", string[]? requiredActions = null)
        {
            RequiredActions = requiredActions ?? [];
            CompanyId = companyId;
            CreatedPassword = "";
            return Task.FromResult(Status);
        }

        public Task<bool> UpdatePasswordAsync(
            string username, string newPassword,
            CancellationToken ct = default, bool temporary = false)
        {
            UpdatedUsername = username;
            UpdatedPassword = newPassword;
            UpdatedTemporary = temporary;
            return Task.FromResult(UpdateSucceeds);
        }

        public Task<bool> RevokeUserSessionsAsync(
            string username, CancellationToken ct = default)
        {
            RevokedUsername = username;
            return Task.FromResult(true);
        }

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
        public CredentialDto? Credential { get; set; }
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
            Task.FromResult(Credential);

        public Task SaveCredentialAsync(
            CredentialDto credential, CancellationToken ct = default)
        {
            Credential = credential;
            return Task.CompletedTask;
        }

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
        FakeSignupRepository signup, FakeKeycloak keycloak,
        FakeCompanyRepository? companies = null,
        FakeUserRepository? users = null) => new(
        companies ?? new FakeCompanyRepository(),
        users ?? new FakeUserRepository(),
        new FakeFileRepository(),
        new MapperConfiguration(
            cfg => cfg.AddProfile<DtoMappingProfile>(),
            NullLoggerFactory.Instance).CreateMapper(),
        new ConfigurationBuilder().Build(), keycloak, signup,
        new FakeCacheService(), new FakeConnectionService());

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

    [Fact]
    public async Task AdminChosenTemporaryPasswordIsUsed()
    {
        var signup = new FakeSignupRepository();
        var keycloak = new FakeKeycloak();
        var request = Request();
        request.TemporaryPassword = "SenhaTeste123";

        var created = await Service(signup, keycloak).CreateAsync(request);

        Assert.Equal("SenhaTeste123", created.GeneratedPassword);
        Assert.Equal("SenhaTeste123", keycloak.CreatedPassword);
        Assert.Contains("UPDATE_PASSWORD", keycloak.RequiredActions);
    }

    [Fact]
    public async Task ShortChosenTemporaryPasswordIsRejectedBeforeProvisioning()
    {
        var signup = new FakeSignupRepository();
        var keycloak = new FakeKeycloak();
        var request = Request();
        request.TemporaryPassword = "curta";

        await Assert.ThrowsAsync<AppException>(
            () => Service(signup, keycloak).CreateAsync(request));

        Assert.Null(signup.Company);
        Assert.Equal("", keycloak.CreatedPassword);
    }

    [Fact]
    public async Task AdminResetGeneratesTemporaryPasswordAndRevokesSessions()
    {
        var companyId = Guid.CreateVersion7();
        var companies = new FakeCompanyRepository();
        companies.Companies[companyId] = new CompanyDto
        {
            Id = companyId,
            Name = "Teste FarolML",
            SuperUserUsername = "Jordao@ASD.com",
            SuperUserEmail = "jordao@asd.com",
        };
        var users = new FakeUserRepository
        {
            Credential = new CredentialDto
            {
                Username = "jordao@asd.com",
                CompanyId = companyId,
                PasswordHash = "old-hash",
            },
        };
        var keycloak = new FakeKeycloak();

        var reset = await Service(
            new FakeSignupRepository(), keycloak, companies, users)
            .ResetManagerPasswordAsync(companyId);

        Assert.True(reset.Ok);
        Assert.Equal("jordao@asd.com", reset.Username);
        Assert.Equal(16, reset.GeneratedPassword.Length);
        Assert.Equal(reset.GeneratedPassword, keycloak.UpdatedPassword);
        Assert.True(keycloak.UpdatedTemporary);
        Assert.Equal("jordao@asd.com", keycloak.RevokedUsername);
        Assert.NotEqual("old-hash", users.Credential?.PasswordHash);
    }

    [Fact]
    public async Task AdminResetFailureKeepsCurrentCredential()
    {
        var companyId = Guid.CreateVersion7();
        var companies = new FakeCompanyRepository();
        companies.Companies[companyId] = new CompanyDto
        {
            Id = companyId,
            Name = "Teste FarolML",
            SuperUserUsername = "jordao@asd.com",
            SuperUserEmail = "jordao@asd.com",
        };
        var users = new FakeUserRepository
        {
            Credential = new CredentialDto
            {
                Username = "jordao@asd.com",
                CompanyId = companyId,
                PasswordHash = "old-hash",
            },
        };
        var keycloak = new FakeKeycloak { UpdateSucceeds = false };

        var error = await Assert.ThrowsAsync<AppException>(
            () => Service(
                new FakeSignupRepository(), keycloak, companies, users)
                .ResetManagerPasswordAsync(companyId));

        Assert.Equal(503, error.StatusCode);
        Assert.Equal("old-hash", users.Credential?.PasswordHash);
        Assert.Equal("", keycloak.RevokedUsername);
    }
}
