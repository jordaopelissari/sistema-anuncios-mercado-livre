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
        public string ClientId => "app-id";
        public string ClientSecret => "app-secret";
        public string RedirectUri => "https://example.com/callback";
        public string ApiBaseUrl => "https://api.example.com";
        public string AuthBaseUrl => "https://auth.example.com";
        public Dictionary<string, string> Form { get; private set; } = [];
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
            Guid companyId, CancellationToken ct = default) =>
            Task.FromResult("");

        public void Invalidate(Guid companyId) { }
    }

    private sealed class StubHandler(
        HttpStatusCode status, string body) : HttpMessageHandler
    {
        public string Url { get; private set; } = "";
        public string Authorization { get; private set; } = "";
        public string RequestBody { get; private set; } = "";
        public HttpMethod Method { get; private set; } = HttpMethod.Get;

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

    private static MercadoLivreTestUserService Build(
        FakeTokens tokens, StubHandler handler, bool useLocal = false)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["MercadoLivre:UseLocalIntegration"] =
                    useLocal ? "true" : "false",
            })
            .Build();
        return new MercadoLivreTestUserService(
            new StubFactory(handler), config, tokens,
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
    public async Task AddsBalanceWithAppToken()
    {
        var tokens = new FakeTokens();
        var handler = new StubHandler(HttpStatusCode.NoContent, "");
        var result = await Build(tokens, handler).AddBalanceAsync(
            new AddMercadoLivreTestUserBalanceDto("123", 20000m));
        Assert.Equal(HttpMethod.Put, handler.Method);
        Assert.Equal(
            "https://api.mercadopago.com/test_user/123/account_money",
            handler.Url);
        Assert.Equal("Bearer app-token", handler.Authorization);
        Assert.Contains("\"amount\":20000", handler.RequestBody);
        Assert.Equal(20000m, result.Amount);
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
            "{\"message\":\"raw-secret-detail\"}");
        var error = await Assert.ThrowsAsync<AppException>(
            () => Build(new FakeTokens(), handler).AddBalanceAsync(
                new AddMercadoLivreTestUserBalanceDto("123", 1000m)));
        Assert.Equal(502, error.StatusCode);
        Assert.DoesNotContain("raw-secret-detail", error.Message);
    }
}
