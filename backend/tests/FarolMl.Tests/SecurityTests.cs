using System.Security.Claims;
using System.Text;
using AutoMapper;
using FarolMl.Api.Middlewares;
using FarolMl.Domain;
using FarolMl.Domain.Profiles;
using FarolMl.Service.ExternalServices.MercadoLivre;
using FarolMl.Service.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Primitives;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FarolMl.Tests;

public sealed class SecurityTests
{
    private static readonly Guid Mine = Guid.CreateVersion7();
    private static readonly Guid Victim = Guid.CreateVersion7();

    private static IMapper Mapper() => new MapperConfiguration(
        cfg => cfg.AddProfile<DtoMappingProfile>(),
        NullLoggerFactory.Instance).CreateMapper();

    private static AdDto VictimAd(FakeAdRepository ads)
    {
        var ad = new AdDto
        {
            Id = Guid.CreateVersion7(),
            CompanyId = Victim,
            Title = "Peça da vítima",
            Price = 100m,
            Stock = 2,
            Stage = "publicado",
        };
        ads.Ads[ad.Id] = ad;
        return ad;
    }

    private static AdService Ads(FakeAdRepository ads) => new(
        ads, new FakeSettingsRepository(), Mapper(),
        new FakeIntegrationService(), new FakeConnectionService(),
        new FakeOutboxService(), new FakeMlConnectionRepository(),
        new FakeCacheService());

    [Fact]
    public async Task AdFromAnotherStoreIsNotFound()
    {
        var ads = new FakeAdRepository();
        var ad = VictimAd(ads);
        var service = Ads(ads);
        await Assert.ThrowsAsync<AppException>(
            () => service.GetAsync(ad.Id, [Mine]));
        await Assert.ThrowsAsync<AppException>(
            () => service.DeleteAsync(ad.Id, [Mine]));
        await Assert.ThrowsAsync<AppException>(
            () => service.ChangeStageAsync(ad.Id, "pausado", [Mine]));
        Assert.Empty(ads.Deleted);
    }

    [Fact]
    public async Task PriceBatchWithForeignAdAppliesNothing()
    {
        var ads = new FakeAdRepository();
        var mine = new AdDto
        {
            Id = Guid.CreateVersion7(), CompanyId = Mine,
            Title = "Minha peça", Price = 50m, Stock = 1,
        };
        ads.Ads[mine.Id] = mine;
        var victim = VictimAd(ads);
        var outbox = new FakeOutboxService();
        var service = new PriceService(
            ads, new FakeCatalogRepository(),
            new FakeMercadoLivreRepository(),
            new FakeIntegrationService(), new FakeSyncService(),
            new FakeConnectionService(), outbox, Mapper());
        await Assert.ThrowsAsync<AppException>(
            () => service.ApplyPriceCorrectionsAsync(
                [new PriceCorrectionDto(mine.Id, 60m),
                 new PriceCorrectionDto(victim.Id, 1m)],
                [Mine]));
        Assert.Equal(0, outbox.Enqueued);
        Assert.Empty(ads.PriceSet);
    }

    [Fact]
    public async Task GlobalSettingsRequirePlatformAdmin()
    {
        var service = new SettingsService(
            new FakeSettingsRepository(), new FakeCompanyRepository(),
            new FakePermissionService(), new FakeCacheService(),
            new FakeConfiguration());
        var dto = new UpdateSettingsDto
        {
            AdTemplateHtml = "<p>invadido</p>",
            SentFields = ["ad_template_html"],
        };
        var error = await Assert.ThrowsAsync<AppException>(
            () => service.UpdateAsync(dto, false, "lojista"));
        Assert.Equal(403, error.StatusCode);
    }

    [Fact]
    public async Task StoreOverridesRequirePermission()
    {
        var companies = new FakeCompanyRepository();
        companies.Companies[Mine] = new CompanyDto { Id = Mine };
        var service = new SettingsService(
            new FakeSettingsRepository(), companies,
            new FakePermissionService(), new FakeCacheService(),
            new FakeConfiguration());
        var dto = new UpdateSettingsDto
        {
            CompanyId = Mine,
            PhotoLimitPerAd = 99,
            SentFields = ["store_id", "photo_limit_per_ad"],
        };
        var error = await Assert.ThrowsAsync<AppException>(
            () => service.UpdateAsync(dto, false, "lojista"));
        Assert.Equal(403, error.StatusCode);
    }

    private static DefaultHttpContext Context(
        string body, string claimStore, bool chunked)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = "/api/v1/ads";
        context.Request.ContentType = "application/json";
        var bytes = Encoding.UTF8.GetBytes(body);
        context.Request.Body = new MemoryStream(bytes);
        context.Request.ContentLength = chunked ? null : bytes.Length;
        context.Response.Body = new MemoryStream();
        context.User = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim("preferred_username", "lojista"),
                new Claim("store_id", claimStore),
            ], "test"));
        return context;
    }

    private static FakeCompanyService Companies(bool active = true)
    {
        var companies = new FakeCompanyService();
        companies.Companies.Add(new CompanyResponseDto(
            Mine, "minha", "Minha Loja", "", "preto", "", "",
            "lojista", "", false, active, "", ["lojista"], 1, 10,
            null, null, "complete"));
        return companies;
    }

    [Fact]
    public async Task ChunkedBodyStoreIdIsChecked()
    {
        var reached = false;
        var middleware = new StoreAccessMiddleware(_ =>
        {
            reached = true;
            return Task.CompletedTask;
        });
        var context = Context(
            "{\"store_id\":\"" + Victim + "\",\"title\":\"x\"}",
            Mine.ToString(), chunked: true);
        await middleware.InvokeAsync(context, Companies());
        Assert.False(reached);
        Assert.Equal(403, context.Response.StatusCode);
    }

    [Fact]
    public async Task RevokedClaimStoreIsRejected()
    {
        var reached = false;
        var middleware = new StoreAccessMiddleware(_ =>
        {
            reached = true;
            return Task.CompletedTask;
        });
        var context = Context("{}", Victim.ToString(), chunked: false);
        await middleware.InvokeAsync(context, Companies());
        Assert.False(reached);
        Assert.Equal(403, context.Response.StatusCode);
    }

    [Fact]
    public async Task InactiveStoreIsRejected()
    {
        var reached = false;
        var middleware = new StoreAccessMiddleware(_ =>
        {
            reached = true;
            return Task.CompletedTask;
        });
        var context = Context(
            "{\"store_id\":\"" + Mine + "\"}",
            Mine.ToString(), chunked: false);
        await middleware.InvokeAsync(context, Companies(active: false));
        Assert.False(reached);
        Assert.Equal(403, context.Response.StatusCode);
    }

    private static IConfiguration Config() => new FakeConfiguration
    {
        ["MercadoLivre:TokenEncryptionKey"] =
            Convert.ToBase64String(new byte[32]),
        ["MercadoLivre:UseLocalIntegration"] = "false",
        ["MercadoLivre:ClientId"] = "123",
    };

    private sealed class FakeConfiguration : IConfiguration
    {
        private readonly Dictionary<string, string> values = [];

        public string this[string key]
        {
            get => values.GetValueOrDefault(key, "");
            set => values[key] = value;
        }

        public IEnumerable<IConfigurationSection> GetChildren() => [];

        public IChangeToken GetReloadToken() =>
            new Microsoft.Extensions.Primitives
                .CancellationChangeToken(CancellationToken.None);

        public IConfigurationSection GetSection(string key) =>
            new FakeSection(key, values.GetValueOrDefault(key, ""));

        private sealed class FakeSection(string key, string value)
            : IConfigurationSection
        {
            public string this[string childKey]
            {
                get => "";
                set { }
            }

            public string Key => key;
            public string Path => key;
            public string Value
            {
                get => value;
                set { }
            }

            public IEnumerable<IConfigurationSection> GetChildren() => [];

            public IChangeToken GetReloadToken() =>
                new CancellationChangeToken(CancellationToken.None);

            public IConfigurationSection GetSection(string childKey) =>
                new FakeSection(childKey, "");
        }
    }

    [Fact]
    public void StateCarriesBrowserNonce()
    {
        var crypto = new MercadoLivreTokenCrypto(Config());
        var nonce = new string('a', 64);
        var state = crypto.SignState(Mine, "lojista", nonce);
        var (companyId, username, carried) = crypto.VerifyState(state);
        Assert.Equal(Mine, companyId);
        Assert.Equal("lojista", username);
        Assert.Equal(nonce, carried);
    }

    [Fact]
    public async Task CallbackWithoutBrowserNonceIsRejected()
    {
        var config = Config();
        var crypto = new MercadoLivreTokenCrypto(config);
        var service = ConnectionService(
            new FakeMlConnectionRepository(),
            new FakeIntegrationService(), config, crypto);
        var state = crypto.SignState(Mine, "lojista", new string('b', 64));
        await Assert.ThrowsAsync<AppException>(
            () => service.HandleCallbackAsync("code", state, ""));
        await Assert.ThrowsAsync<AppException>(
            () => service.HandleCallbackAsync(
                "code", state, new string('c', 64)));
    }

    private static MercadoLivreConnectionService ConnectionService(
        FakeMlConnectionRepository connections,
        FakeIntegrationService integration,
        IConfiguration config,
        MercadoLivreTokenCrypto crypto)
    {
        var tokens = new MercadoLivreTokenService(
            new FakeHttpClientFactory(), config,
            new FakeScopeFactory(), crypto,
            NullLogger<MercadoLivreTokenService>.Instance);
        return new MercadoLivreConnectionService(
            connections, new FakeMercadoLivreRepository(), integration,
            new FakeSyncService(), new FakePostSaleService(), tokens,
            crypto, new FakeHttpClientFactory(),
            new FakeLinkGateService(), config,
            NullLogger<MercadoLivreConnectionService>.Instance);
    }

    [Fact]
    public async Task WebhookItemFromAnotherSellerIsDiscarded()
    {
        var config = Config();
        var crypto = new MercadoLivreTokenCrypto(config);
        var connections = new FakeMlConnectionRepository
        {
            Connection = new MlConnectionDto
            {
                CompanyId = Mine, MlUserId = 111, Status = "connected",
            },
        };
        connections.Events.Add(new MlWebhookEventDto
        {
            Id = Guid.CreateVersion7(),
            EventId = "evt-1",
            Topic = "items",
            Resource = "/items/MLB123",
            MlUserId = 111,
        });
        var integration = new FakeIntegrationService
        {
            IsLocal = false,
            Item = new MlItemSnapshot(
                "MLB123", "Peça alheia", 10m, 1, "", "novo", "",
                false, "publicado", 0, null, SellerId: 999),
        };
        var service = ConnectionService(
            connections, integration, config, crypto);
        await service.ProcessWebhookEventsAsync();
        Assert.Equal(0, connections.Imported);
    }

    private sealed class FakeHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }

    private sealed class FakeScopeFactory
        : Microsoft.Extensions.DependencyInjection.IServiceScopeFactory
    {
        public Microsoft.Extensions.DependencyInjection.IServiceScope
            CreateScope() => throw new NotImplementedException();
    }
}
