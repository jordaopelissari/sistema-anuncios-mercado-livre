using System.Reflection;
using AutoMapper;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;
using FarolMl.Domain.Profiles;
using FarolMl.Service.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FarolMl.Tests;

public sealed class GeneratedPasswordAndPermissionTests
{
    private class StubProxy : DispatchProxy
    {
        protected override object? Invoke(
            MethodInfo? targetMethod, object?[]? args)
        {
            var type = targetMethod!.ReturnType;
            if (type == typeof(Task)) return Task.CompletedTask;
            if (type.IsGenericType
                && type.GetGenericTypeDefinition() == typeof(Task<>))
            {
                var resultType = type.GetGenericArguments()[0];
                object? value = resultType.IsValueType
                    ? Activator.CreateInstance(resultType)
                    : null;
                return typeof(Task).GetMethod(
                        nameof(Task.FromResult))!
                    .MakeGenericMethod(resultType)
                    .Invoke(null, [value]);
            }
            return type.IsValueType
                ? Activator.CreateInstance(type)
                : null;
        }

        public static T Create<T>() where T : class =>
            DispatchProxy.Create<T, StubProxy>();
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

    private static CompanyService CompanyServiceWithLength(
        string? configuredLength)
    {
        var values = configuredLength is null
            ? new Dictionary<string, string?>()
            : new Dictionary<string, string?>
            {
                ["Passwords:GeneratedLength"] = configuredLength,
            };
        return new CompanyService(
            new FakeCompanyRepository(),
            new FakeUsers(),
            StubProxy.Create<IFileRepository>(),
            new MapperConfiguration(
                cfg => cfg.AddProfile<DtoMappingProfile>(),
                NullLoggerFactory.Instance).CreateMapper(),
            new ConfigurationBuilder()
                .AddInMemoryCollection(values)
                .Build(),
            StubProxy.Create<IKeycloakProvisioningService>(),
            StubProxy.Create<ISignupRepository>(),
            new FakeCacheService(),
            new FakeConnectionService());
    }

    [Theory]
    [InlineData("3", 10)]
    [InlineData("0", 10)]
    [InlineData("-5", 10)]
    [InlineData("10", 10)]
    [InlineData("20", 20)]
    [InlineData(null, 16)]
    public async Task GeneratedPasswordLengthIsClampedToAtLeastTen(
        string? configuredLength, int expectedLength)
    {
        var password = await CompanyServiceWithLength(configuredLength)
            .GenerateNewPasswordAsync(
                "super@farolml.com.br", Guid.CreateVersion7(), "comum");

        Assert.Equal(expectedLength, password.Length);
    }

    private static (PermissionService Service, Guid CompanyId) PermissionSetup(
        bool superUserDisabled, bool canConnectMercadoLivre)
    {
        var companyId = Guid.CreateVersion7();
        var companies = new FakeCompanyRepository();
        companies.Companies[companyId] = new CompanyDto
        {
            Id = companyId,
            SuperUserUsername = "super@farolml.com.br",
            SuperUserEmail = "super@farolml.com.br",
            SuperUserDisabled = superUserDisabled,
            Active = true,
        };
        var users = new FakeUsers();
        users.Permissions.Add(new UserPermissionDto
        {
            CompanyId = companyId,
            Username = "super@farolml.com.br",
            Email = "super@farolml.com.br",
            CanConnectMercadoLivre = canConnectMercadoLivre,
        });
        return (new PermissionService(users, companies), companyId);
    }

    [Fact]
    public async Task DisabledSuperUserCannotManageMercadoLivreConnection()
    {
        var (service, companyId) = PermissionSetup(
            superUserDisabled: true, canConnectMercadoLivre: true);

        Assert.False(await service.CanManageMercadoLivreConnectionAsync(
            companyId, "super@farolml.com.br", isPlatformAdmin: false));
        Assert.False(await service.CanManagePeopleAsync(
            companyId, "super@farolml.com.br", isPlatformAdmin: false));
    }

    [Fact]
    public async Task EnabledSuperUserWithPermissionCanManageConnection()
    {
        var (service, companyId) = PermissionSetup(
            superUserDisabled: false, canConnectMercadoLivre: true);

        Assert.True(await service.CanManageMercadoLivreConnectionAsync(
            companyId, "super@farolml.com.br", isPlatformAdmin: false));
    }

    [Fact]
    public async Task EnabledSuperUserWithoutPermissionCannotManageConnection()
    {
        var (service, companyId) = PermissionSetup(
            superUserDisabled: false, canConnectMercadoLivre: false);

        Assert.False(await service.CanManageMercadoLivreConnectionAsync(
            companyId, "super@farolml.com.br", isPlatformAdmin: false));
    }

    [Fact]
    public async Task PlatformAdminStillManagesConnectionWhenSuperUserDisabled()
    {
        var (service, companyId) = PermissionSetup(
            superUserDisabled: true, canConnectMercadoLivre: false);

        Assert.True(await service.CanManageMercadoLivreConnectionAsync(
            companyId, "admin@farolml.com.br", isPlatformAdmin: true));
    }
}
