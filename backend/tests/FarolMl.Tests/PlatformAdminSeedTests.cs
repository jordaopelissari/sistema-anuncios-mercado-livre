using System.Net;
using System.Text;
using FarolMl.Domain.Enums;
using FarolMl.Service.ExternalServices;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FarolMl.Tests;

public sealed class PlatformAdminSeedTests
{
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

    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine([RepoRoot(), .. parts]));

    [Fact]
    public void MasterUsernameComesFromEnvironmentWithDefault()
    {
        const string expected =
            "${KEYCLOAK_ADMIN_USERNAME:-administradorFarol}";
        foreach (var compose in new[]
        {
            "docker-compose.infra.yml",
            "docker-compose.app.yml",
            "docker-compose.prod.yml",
        })
        {
            var content = Read(compose);
            Assert.Contains(expected, content);
            Assert.DoesNotContain("KEYCLOAK_ADMIN: admin", content);
            Assert.DoesNotContain(
                "Keycloak__Provisioning__AdminUsername: admin", content);
        }
        Assert.Contains(
            "\"AdminUsername\": \"administradorFarol\"",
            Read("backend", "src", "FarolMl.Api", "appsettings.json"));
        Assert.Contains(
            "\"AdminUsername\": \"administradorFarol\"",
            Read("backend", "src", "FarolMl.Worker", "appsettings.json"));
    }

    [Fact]
    public void PlatformAdminSeedAppliesTemporaryPasswordWithoutCredential()
    {
        var infra = Read("docker-compose.infra.yml");
        Assert.Contains("ensure_platform_admin otavio.admin", infra);
        Assert.Contains("ensure_platform_admin jordao.admin", infra);
        Assert.Contains("PLATFORM_ADMIN_OTAVIO_PASSWORD", infra);
        Assert.Contains("PLATFORM_ADMIN_JORDAO_PASSWORD", infra);
        Assert.Contains("\"users/$$existing/credentials\"", infra);
        Assert.Contains("grep -qx password", infra);
        Assert.Contains("--new-password \"$$initial\" --temporary", infra);
        Assert.Contains("admin_seed_failed=1", infra);
        Assert.Contains("exit 1", infra);
        Assert.Contains("csv_id_for()", infra);
        Assert.Contains("| csv_id_for \"$$username\")", infra);
        Assert.DoesNotContain(" awk ", infra);
        var prod = Read("docker-compose.prod.yml");
        Assert.Contains(
            "PLATFORM_ADMIN_JORDAO_PASSWORD: "
            + "${PLATFORM_ADMIN_JORDAO_PASSWORD:-}", prod);
        Assert.Contains(
            "PLATFORM_ADMIN_OTAVIO_PASSWORD: "
            + "${PLATFORM_ADMIN_OTAVIO_PASSWORD:-}", prod);
    }

    [Fact]
    public async Task ProvisioningUsesConfiguredMasterUsername()
    {
        var handler = new CapturingHandler();
        var config = new ConfigurationBuilder()
            .AddJsonStream(new MemoryStream(Encoding.UTF8.GetBytes(
                "{\"Keycloak\":{\"Url\":\"http://keycloak:8080\","
                + "\"Realm\":\"MP-IA\",\"Provisioning\":{"
                + "\"Enabled\":true,"
                + "\"AdminUsername\":\"administradorFarol\","
                + "\"AdminPassword\":\"test-only\"}}}")))
            .Build();
        var service = new KeycloakProvisioningService(
            new StubHttpClientFactory(handler), config,
            NullLogger<KeycloakProvisioningService>.Instance);
        var status = await service.CreateUserAsync(
            "loja.teste", "loja@example.com", "test-only", "comum",
            Guid.CreateVersion7());
        Assert.Equal(KeycloakProvisioningStatus.Failed, status);
        Assert.Contains(
            "/realms/master/protocol/openid-connect/token",
            handler.RequestUri);
        Assert.Contains("username=administradorFarol", handler.Body);
        Assert.DoesNotContain("username=admin&", handler.Body);
    }

    private sealed class StubHttpClientFactory(HttpMessageHandler handler)
        : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler);
    }

    private sealed class CapturingHandler : HttpMessageHandler
    {
        public string RequestUri { get; private set; } = "";

        public string Body { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri?.ToString() ?? "";
            Body = request.Content is null
                ? ""
                : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                Content = new StringContent(
                    "{\"error\":\"invalid_grant\"}"),
            };
        }
    }
}
