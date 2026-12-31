using System.Net;
using System.Text;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;
using FarolMl.Service.ExternalServices.MercadoLivre;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FarolMl.Tests;

public sealed class MercadoLivreTestUserTests
{
    private sealed class FakeTokens : IMercadoLivreTokenService
    {
        public string ClientId => "999";
        public string ClientSecret => "app-secret";
        public string RedirectUri => "https://example.com/callback";
        public string ApiBaseUrl => "https://api.example.com";
        public string AuthBaseUrl => "https://auth.example.com";
        public Dictionary<string, string> Form { get; private set; } = [];
        public Guid SellerCompanyId { get; private set; }
        public string SellerToken { get; set; } =
            "APP_USR-999-123-hash-456";
        public void EnsureConfigured() { }

        public Task<(string AccessToken, string RefreshToken, int ExpiresIn,
            string Scope, long UserId)> RequestTokenAsync(
            Dictionary<string, string> form, CancellationToken ct = default)
        {
            Form = form;
            return Task.FromResult(
                ("app-token", "", 21600, "", 0L));
        }

        public Task<string> GetSellerTokenAsync(
            Guid companyId, CancellationToken ct = default)
        {
            SellerCompanyId = companyId;
            return Task.FromResult(SellerToken);
        }

        public void Invalidate(Guid companyId) { }
    }

    private sealed class StubHandler(
        HttpStatusCode status, string body) : HttpMessageHandler
    {
        public string Url { get; private set; } = "";
        public string Authorization { get; private set; } = "";
        public string RequestBody { get; private set; } = "";
        public HttpMethod Method { get; private set; } = HttpMethod.Get;
        public Exception? Failure { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken ct)
        {
            Method = request.Method;
            Url = request.RequestUri?.ToString() ?? "";
            Authorization =
                request.Headers.Authorization?.ToString() ?? "";
            RequestBody = request.Content is null
                ? ""
                : await request.Content.ReadAsStringAsync(ct);
            if (Failure is not null) throw Failure;
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(
                    body, Encoding.UTF8, "application/json"),
            };
        }
    }

    private sealed class StubFactory(
        HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler);
    }

    private static readonly Guid TestSellerCompanyId =
        Guid.Parse("01900000-0000-7000-8000-000000000001");

    private static MercadoLivreTestUserService Build(
        FakeTokens tokens, StubHandler handler, bool useLocal = false,
        FakeMlConnectionRepository? connections = null)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["MercadoLivre:UseLocalIntegration"] =
                    useLocal ? "true" : "false",
            })
            .Build();
        connections ??= new FakeMlConnectionRepository
        {
            Connection = new MlConnectionDto
            {
                CompanyId = TestSellerCompanyId,
                MlUserId = 456,
                Nickname = "TESTUSER456",
                Status = "connected",
                RefreshTokenEncrypted = "encrypted",
            },
        };
        return new MercadoLivreTestUserService(
            new StubFactory(handler), config, tokens, connections,
            NullLogger<MercadoLivreTestUserService>.Instance);
    }

    [Fact]
    public async Task CreatesTestUserWithAppToken()
    {
        var tokens = new FakeTokens();
        var handler = new StubHandler(HttpStatusCode.Created,
            """{"id":123,"nickname":"TESTUSER123","email":"t@example.com","password":"secret-pass"}""");
        var user = await Build(tokens, handler).CreateAsync("seller");
        Assert.Equal("client_credentials", tokens.Form["grant_type"]);
        Assert.Equal("https://api.example.com/users/test_user",
            handler.Url);
        Assert.Equal("Bearer app-token", handler.Authorization);
        Assert.Contains("\"site_id\":\"MLB\"", handler.RequestBody);
        Assert.Equal("seller", user.Role);
        Assert.Equal(123, user.Id);
        Assert.Equal("TESTUSER123", user.Nickname);
        Assert.Equal("secret-pass", user.Password);
    }

    [Fact]
    public async Task MlErrorDoesNotLeakBody()
    {
        var handler = new StubHandler(HttpStatusCode.Forbidden,
            """{"message":"raw-secret-detail"}""");
        var error = await Assert.ThrowsAsync<AppException>(
            () => Build(new FakeTokens(), handler).CreateAsync("buyer"));
        Assert.Equal(502, error.StatusCode);
        Assert.DoesNotContain("raw-secret-detail", error.Message);
    }

    [Fact]
    public async Task LocalIntegrationIsRefused()
    {
        var handler = new StubHandler(HttpStatusCode.Created, "{}");
        var error = await Assert.ThrowsAsync<AppException>(
            () => Build(new FakeTokens(), handler, useLocal: true)
                .CreateAsync("seller"));
        Assert.Equal(409, error.StatusCode);
        Assert.Equal("", handler.Url);
    }

    [Fact]
    public async Task InvalidRoleIsRefused()
    {
        var handler = new StubHandler(HttpStatusCode.Created, "{}");
        var error = await Assert.ThrowsAsync<AppException>(
            () => Build(new FakeTokens(), handler).CreateAsync("admin"));
        Assert.Equal("invalid_test_user_role", error.Code);
        Assert.Equal("", handler.Url);
    }

    [Fact]
    public async Task AddsBalanceWithConnectedTestSellerOAuthToken()
    {
        var tokens = new FakeTokens();
        var handler = new StubHandler(HttpStatusCode.NoContent, "");
        var result = await Build(tokens, handler).AddBalanceAsync(
            new AddMercadoLivreTestUserBalanceDto("123", 20000m));
        Assert.Equal(HttpMethod.Put, handler.Method);
        Assert.Equal(
            "https://api.mercadopago.com/test_user/123/account_money",
            handler.Url);
        Assert.Empty(tokens.Form);
        Assert.Equal(TestSellerCompanyId, tokens.SellerCompanyId);
        Assert.Equal("Bearer APP_USR-999-123-hash-456",
            handler.Authorization);
        Assert.Contains("\"amount\":20000", handler.RequestBody);
        Assert.Equal(20000m, result.Amount);
    }

    [Fact]
    public async Task BalanceWithoutConnectedTestSellerIsRefused()
    {
        var handler = new StubHandler(HttpStatusCode.NoContent, "");
        var error = await Assert.ThrowsAsync<AppException>(
            () => Build(
                    new FakeTokens(), handler,
                    connections: new FakeMlConnectionRepository())
                .AddBalanceAsync(
                    new AddMercadoLivreTestUserBalanceDto("123", 1000m)));
        Assert.Equal("ml_test_seller_not_connected", error.Code);
        Assert.Equal(409, error.StatusCode);
        Assert.Equal("", handler.Url);
    }

    [Fact]
    public async Task BalanceDoesNotUseConnectedRealSellerToken()
    {
        var handler = new StubHandler(HttpStatusCode.NoContent, "");
        var connections = new FakeMlConnectionRepository
        {
            Connection = new MlConnectionDto
            {
                CompanyId = TestSellerCompanyId,
                MlUserId = 456,
                Nickname = "LOJA_REAL",
                Status = "connected",
                RefreshTokenEncrypted = "encrypted",
            },
        };
        var error = await Assert.ThrowsAsync<AppException>(
            () => Build(new FakeTokens(), handler,
                    connections: connections)
                .AddBalanceAsync(
                    new AddMercadoLivreTestUserBalanceDto("123", 1000m)));
        Assert.Equal("ml_test_seller_not_connected", error.Code);
        Assert.Equal("", handler.Url);
    }

    [Theory]
    [InlineData("0", 1000)]
    [InlineData("123", 99)]
    [InlineData("123", 50001)]
    public async Task InvalidBalanceIsRefused(string userId, decimal amount)
    {
        var handler = new StubHandler(HttpStatusCode.NoContent, "");
        await Assert.ThrowsAsync<AppException>(
            () => Build(new FakeTokens(), handler).AddBalanceAsync(
                new AddMercadoLivreTestUserBalanceDto(userId, amount)));
        Assert.Equal("", handler.Url);
    }

    [Fact]
    public async Task BalanceErrorDoesNotLeakBody()
    {
        var handler = new StubHandler(HttpStatusCode.Forbidden,
            "{\"code\":\"PA_UNAUTHORIZED\",\"message\":\"raw-secret-detail\"}");
        var error = await Assert.ThrowsAsync<AppException>(
            () => Build(new FakeTokens(), handler).AddBalanceAsync(
                new AddMercadoLivreTestUserBalanceDto("123", 1000m)));
        Assert.Equal(502, error.StatusCode);
        Assert.Contains("status 403", error.Message);
        Assert.Contains("PA_UNAUTHORIZED", error.Message);
        Assert.DoesNotContain("raw-secret-detail", error.Message);
    }

    [Fact]
    public async Task BalanceNetworkFailureIsUnknownOutcome()
    {
        var handler = new StubHandler(HttpStatusCode.NoContent, "")
        {
            Failure = new HttpRequestException("connection reset"),
        };
        var error = await Assert.ThrowsAsync<AppException>(
            () => Build(new FakeTokens(), handler).AddBalanceAsync(
                new AddMercadoLivreTestUserBalanceDto("123", 1000m)));
        Assert.Equal(502, error.StatusCode);
        Assert.Equal("ml_test_user_balance_unknown", error.Code);
        Assert.Contains("Resultado desconhecido", error.Message);
        Assert.Contains("Não repita", error.Message);
    }

    [Fact]
    public async Task BalanceRefusesTokenFromAnotherSeller()
    {
        var handler = new StubHandler(HttpStatusCode.NoContent, "");
        var tokens = new FakeTokens
        {
            SellerToken = "APP_USR-999-123-hash-789",
        };
        var error = await Assert.ThrowsAsync<AppException>(
            () => Build(tokens, handler).AddBalanceAsync(
                new AddMercadoLivreTestUserBalanceDto("123", 1000m)));
        Assert.Equal("ml_test_seller_token_mismatch", error.Code);
        Assert.Equal("", handler.Url);
    }
    [Fact]
    public async Task BalanceNotFoundExplainsMismatchedTestPair()
    {
        var handler = new StubHandler(HttpStatusCode.NotFound, "{}");
        var error = await Assert.ThrowsAsync<AppException>(
            () => Build(new FakeTokens(), handler).AddBalanceAsync(
                new AddMercadoLivreTestUserBalanceDto("123", 1000m)));
        Assert.Equal(422, error.StatusCode);
        Assert.Equal("ml_test_user_balance_not_found", error.Code);
        Assert.Contains("mesmo", error.Message);
        Assert.Contains("nenhum saldo", error.Message);
    }
    [Fact]
    public async Task BalanceWithTwoTestSellersIsAmbiguous()
    {
        var handler = new StubHandler(HttpStatusCode.NoContent, "");
        var connections = new FakeMlConnectionRepository
        {
            Connections =
            [
                new MlConnectionDto
                {
                    CompanyId = TestSellerCompanyId,
                    MlUserId = 456,
                    Nickname = "TESTUSER456",
                    Status = "connected",
                    RefreshTokenEncrypted = "encrypted",
                },
                new MlConnectionDto
                {
                    CompanyId = Guid.NewGuid(),
                    MlUserId = 789,
                    Nickname = "TESTUSER789",
                    Status = "connected",
                    RefreshTokenEncrypted = "encrypted",
                },
            ],
        };
        var error = await Assert.ThrowsAsync<AppException>(
            () => Build(new FakeTokens(), handler,
                    connections: connections)
                .AddBalanceAsync(
                    new AddMercadoLivreTestUserBalanceDto("123", 1000m)));
        Assert.Equal("ml_test_seller_ambiguous", error.Code);
        Assert.Equal("", handler.Url);
    }
}
