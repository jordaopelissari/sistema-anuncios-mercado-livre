using System.Net;
using System.Text;
using System.Text.Json;
using AutoMapper;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;
using FarolMl.Service.ExternalServices.MercadoLivre;
using FarolMl.Service.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FarolMl.Tests;

public sealed class PublishApiTests
{
    private sealed class Handler : HttpMessageHandler
    {
        public List<(string Method, string Url, string Body)> Calls = [];
        public bool UserProductSeller;
        public bool RejectTitleOnce;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken ct)
        {
            var body = request.Content is null
                ? "" : await request.Content.ReadAsStringAsync(ct);
            var url = request.RequestUri!.ToString();
            Calls.Add((request.Method.Method, url, body));
            if (RejectTitleOnce && request.Method == HttpMethod.Post
                && url.EndsWith("/items") && body.Contains("\"title\""))
            {
                RejectTitleOnce = false;
                return new HttpResponseMessage(HttpStatusCode.BadRequest)
                {
                    Content = new StringContent(
                        """{"message":"family_name is required","cause":[{"message":"The fields [title] are invalid"}]}""",
                        Encoding.UTF8, "application/json"),
                };
            }
            var json = url switch
            {
                var u when u.Contains("/users/me") => UserProductSeller
                    ? """{"id":1,"tags":["user_product_seller"]}"""
                    : """{"id":1,"tags":[]}""",
                var u when u.Contains("domain_discovery") =>
                    """[{"category_id":"MLB1055","attributes":[{"id":"BRAND","value_name":"Apple"}]}]""",
                var u when u.Contains("/categories/") =>
                    """[{"id":"MODEL","value_type":"string","tags":{"required":true}},{"id":"GTIN","value_type":"string","tags":{"required":true}}]""",
                var u when u.Contains("/products/") =>
                    """{"name":"Par Farol Milha Gol Parati Saveiro G3 Orgus Original Novo Lado Direito","category_id":"MLB1055","pictures":[{"secure_url":"https://http2.mlstatic.com/catalog.jpg"}],"attributes":[{"id":"BRAND","value_name":"Orgus"}]}""",
                var u when u.Contains("/pictures/items/upload") =>
                    """{"id":"PIC123"}""",
                var u when u.EndsWith("/items") =>
                    """{"id":"MLB1234567890"}""",
                var u when u.Contains("attributes=pictures") =>
                    """{"pictures":[{"secure_url":"https://http2.mlstatic.com/pic.jpg"}]}""",
                _ => """{}""",
            };
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    json, Encoding.UTF8, "application/json"),
            };
        }
    }

    private sealed class Factory(Handler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            new(handler, disposeHandler: false);
    }

    private sealed class Tokens : IMercadoLivreTokenService
    {
        public string ClientId => "1";
        public string ClientSecret => "secret";
        public string RedirectUri => "https://example.com/callback";
        public string ApiBaseUrl => "https://api.mercadolibre.com";
        public string AuthBaseUrl => "https://auth.mercadolivre.com.br";
        public void EnsureConfigured() { }
        public Task<(string, string, int, string, long)> RequestTokenAsync(
            Dictionary<string, string> form,
            CancellationToken ct = default) =>
            Task.FromResult(("app", "", 3600, "", 1L));
        public Task<string> GetSellerTokenAsync(
            Guid companyId, CancellationToken ct = default) =>
            Task.FromResult("seller-token");
        public void Invalidate(Guid companyId) { }
    }

    private sealed class Files : IFileRepository
    {
        public string ExternalUrl = "";
        public Task<StoredFileDto?> GetAsync(
            Guid key, CancellationToken ct = default) =>
            Task.FromResult<StoredFileDto?>(new StoredFileDto
            {
                Key = key,
                MimeType = "image/jpeg",
                ContentBase64 = Convert.ToBase64String([1, 2, 3]),
                ExternalUrl = ExternalUrl,
            });
        public Task SaveAsync(
            StoredFileDto file, CancellationToken ct = default) =>
            Task.CompletedTask;
        public Task SetExternalUrlAsync(
            Guid key, string externalUrl,
            CancellationToken ct = default)
        {
            ExternalUrl = externalUrl;
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task PublishPostsRealItemWithCategoryAttributesAndPhoto()
    {
        var handler = new Handler();
        var files = new Files();
        var service = new MercadoLivreApiIntegrationService(
            new Factory(handler),
            new ConfigurationBuilder().Build(),
            new Tokens(),
            files,
            NullLogger<MercadoLivreApiIntegrationService>.Instance);
        var ad = new AdDto
        {
            Id = Guid.CreateVersion7(),
            CompanyId = Guid.CreateVersion7(),
            Title = "Apple iPhone 16 Pro Max 256GB",
            PhotoKey = Guid.CreateVersion7(),
            Price = 9999m,
            Stock = 2,
            Sku = "IPH16",
            Barcode = "7890000000000",
            Notes = "Descricao do anuncio",
        };

        var result = await service.PublishAdAsync(ad);

        Assert.True(result.Updated);
        Assert.Equal("MLB1234567890", result.MlId);
        var post = Assert.Single(handler.Calls,
            c => c.Method == "POST" && c.Url.EndsWith("/items"));
        using var payload = JsonDocument.Parse(post.Body);
        Assert.Equal("MLB1055",
            payload.RootElement.GetProperty("category_id").GetString());
        Assert.Equal(9999m,
            payload.RootElement.GetProperty("price").GetDecimal());
        Assert.Equal("PIC123", payload.RootElement
            .GetProperty("pictures")[0].GetProperty("id").GetString());
        var attributes = payload.RootElement.GetProperty("attributes")
            .EnumerateArray()
            .Select(a => a.GetProperty("id").GetString())
            .ToList();
        Assert.Contains("BRAND", attributes);
        Assert.Contains("MODEL", attributes);
        Assert.Contains("GTIN", attributes);
        Assert.Contains(handler.Calls,
            c => c.Url.Contains("/pictures/items/upload"));
        Assert.Contains(handler.Calls,
            c => c.Method == "PUT" && c.Url.Contains("/description"));
    }

    [Fact]
    public async Task PublishWithoutPhotoKeyUsesCatalogPicture()
    {
        var handler = new Handler();
        var service = new MercadoLivreApiIntegrationService(
            new Factory(handler),
            new ConfigurationBuilder().Build(),
            new Tokens(),
            new Files(),
            NullLogger<MercadoLivreApiIntegrationService>.Instance);
        var ad = new AdDto
        {
            Id = Guid.CreateVersion7(),
            CompanyId = Guid.CreateVersion7(),
            Title = "Par Farol Milha Gol Parati Saveiro G3 Orgus",
            PhotoKey = null,
            Price = 9599m,
            Stock = 2,
            CatalogListing = true,
            CatalogProductId = "MLB5836240951",
        };

        var result = await service.PublishAdAsync(ad);

        Assert.Equal("MLB1234567890", result.MlId);
        var post = Assert.Single(handler.Calls,
            c => c.Method == "POST" && c.Url.EndsWith("/items"));
        using var payload = JsonDocument.Parse(post.Body);
        Assert.Equal(
            "https://http2.mlstatic.com/catalog.jpg",
            payload.RootElement.GetProperty("pictures")[0]
                .GetProperty("source").GetString());
    }

    [Fact]
    public async Task PublishCatalogForUserProductSellerSendsFamilyName()
    {
        var handler = new Handler { UserProductSeller = true };
        var service = new MercadoLivreApiIntegrationService(
            new Factory(handler),
            new ConfigurationBuilder().Build(),
            new Tokens(),
            new Files(),
            NullLogger<MercadoLivreApiIntegrationService>.Instance);
        var ad = new AdDto
        {
            Id = Guid.CreateVersion7(),
            CompanyId = Guid.CreateVersion7(),
            Title = "Par Farol Milha Gol Parati Saveiro G3 Orgus",
            PhotoKey = null,
            Price = 9599m,
            Stock = 2,
            CatalogListing = true,
            CatalogProductId = "MLB5836240951",
        };

        var result = await service.PublishAdAsync(ad);

        Assert.Equal("MLB1234567890", result.MlId);
        var post = Assert.Single(handler.Calls,
            c => c.Method == "POST" && c.Url.EndsWith("/items"));
        using var payload = JsonDocument.Parse(post.Body);
        Assert.False(payload.RootElement.TryGetProperty(
            "title", out _));
        var familyName = payload.RootElement
            .GetProperty("family_name").GetString();
        Assert.Equal(
            "Par Farol Milha Gol Parati Saveiro G3 Orgus Original Novo",
            familyName);
        Assert.True(familyName!.Length <= 60);
        Assert.Equal("MLB5836240951", payload.RootElement
            .GetProperty("catalog_product_id").GetString());
    }

    [Fact]
    public async Task PublishRetriesWithFamilyNameAfterMl400()
    {
        var handler = new Handler { RejectTitleOnce = true };
        var service = new MercadoLivreApiIntegrationService(
            new Factory(handler),
            new ConfigurationBuilder().Build(),
            new Tokens(),
            new Files(),
            NullLogger<MercadoLivreApiIntegrationService>.Instance);
        var ad = new AdDto
        {
            Id = Guid.CreateVersion7(),
            CompanyId = Guid.CreateVersion7(),
            Title = "Farol Principal Uno Fiorino 2011 Vivace",
            PhotoKey = Guid.CreateVersion7(),
            Price = 9599m,
            Stock = 2,
        };

        var result = await service.PublishAdAsync(ad);

        Assert.Equal("MLB1234567890", result.MlId);
        var posts = handler.Calls
            .Where(c => c.Method == "POST" && c.Url.EndsWith("/items"))
            .ToList();
        Assert.Equal(2, posts.Count);
        using var first = JsonDocument.Parse(posts[0].Body);
        Assert.True(first.RootElement.TryGetProperty("title", out _));
        using var second = JsonDocument.Parse(posts[1].Body);
        Assert.False(second.RootElement.TryGetProperty("title", out _));
        Assert.Equal(ad.Title, second.RootElement
            .GetProperty("family_name").GetString());
    }

    [Fact]
    public async Task CreateAdIgnoresClientInventedMlIdAndStage()
    {
        var ads = new FakeAdRepository();
        var service = new AdService(
            ads,
            new FakeSettingsRepository(),
            new MapperConfiguration(
                cfg => cfg.AddProfile<
                    FarolMl.Domain.Profiles.DtoMappingProfile>(),
                NullLoggerFactory.Instance).CreateMapper(),
            new FakeIntegrationService(),
            new FakeConnectionService(),
            new FakeOutboxService(),
            new FakeMlConnectionRepository(),
            new FakeCacheService());
        var companyId = Guid.CreateVersion7();

        var id = await service.CreateAsync(new AdUpsertDto
        {
            CompanyId = companyId,
            Title = "Produto",
            Price = 100m,
            Stock = 1,
            MlId = "MLB9999999999",
            Stage = "publicado",
            SentFields = ["title", "price", "stock", "ml_id", "stage"],
        }, [companyId]);

        Assert.Equal("", ads.Ads[id].MlId);
        Assert.Equal("revisao", ads.Ads[id].Stage);
    }
}


public sealed class PublishPhotoTests
{
    private sealed class MemoryFiles : IFileRepository
    {
        public StoredFileDto? Saved;
        public Task<StoredFileDto?> GetAsync(
            Guid key, CancellationToken ct = default) =>
            Task.FromResult<StoredFileDto?>(null);
        public Task SaveAsync(
            StoredFileDto file, CancellationToken ct = default)
        {
            Saved = file;
            return Task.CompletedTask;
        }
        public Task SetExternalUrlAsync(
            Guid key, string externalUrl,
            CancellationToken ct = default) => Task.CompletedTask;
    }

    [Fact]
    public async Task SaveImageStoresRealPhotoFile()
    {
        var files = new MemoryFiles();
        var service = new FileService(files);
        var jpeg = Convert.ToBase64String(
            [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3]);

        var key = await service.SaveImageAsync(jpeg, "image/jpeg");

        Assert.NotEqual(Guid.Empty, key);
        Assert.Equal(key, files.Saved!.Key);
        Assert.Equal("image/jpeg", files.Saved.MimeType);
    }

    [Fact]
    public async Task SaveImageRejectsNonImage()
    {
        var service = new FileService(new MemoryFiles());
        var text = Convert.ToBase64String(
            System.Text.Encoding.UTF8.GetBytes("not an image"));

        await Assert.ThrowsAsync<AppException>(
            () => service.SaveImageAsync(text, "image/jpeg"));
    }
}
