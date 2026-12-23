using System.Net;
using System.Text;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;
using FarolMl.Service.ExternalServices.MercadoLivre;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FarolMl.Tests;

public sealed class Sync410Tests
{
    private sealed class Handler : HttpMessageHandler
    {
        public List<string> Calls = [];
        public Func<string, (HttpStatusCode Status, string Json)> Route =
            _ => (HttpStatusCode.OK, "{}");

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken ct)
        {
            var url = request.RequestUri!.ToString();
            Calls.Add(request.Method.Method + " " + url);
            var (status, json) = Route(url);
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(
                    json, Encoding.UTF8, "application/json"),
            });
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

    private static MercadoLivreApiIntegrationService Create(Handler handler)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["MercadoLivre:MaxRequestsPerSecondPerCompany"] = "20",
            })
            .Build();
        return new MercadoLivreApiIntegrationService(
            new Factory(handler), config, new Tokens(), new Files(),
            NullLogger<MercadoLivreApiIntegrationService>.Instance);
    }

    private static string ItemJson(string mlId) =>
        "{\"id\":\"" + mlId + "\",\"title\":\"Produto\",\"price\":10," +
        "\"available_quantity\":2,\"status\":\"active\"," +
        "\"condition\":\"new\",\"sold_quantity\":0,\"seller_id\":7}";

    [Fact]
    public async Task GetItemsUsesBulkEndpoint()
    {
        var handler = new Handler
        {
            Route = url => url.Contains("/items/bulk?ids=MLB1")
                ? (HttpStatusCode.OK,
                    "[{\"code\":200,\"body\":" + ItemJson("MLB1") + "}]")
                : (HttpStatusCode.Gone, "{}"),
        };
        var service = Create(handler);

        var items = await service.GetItemsAsync(
            Guid.CreateVersion7(), ["MLB1"]);

        var item = Assert.Single(items);
        Assert.Equal("MLB1", item.MlId);
        Assert.DoesNotContain(handler.Calls,
            c => c.Contains("/items?ids="));
    }

    [Fact]
    public async Task GetItemsFallsBackToSingleReadsOn410()
    {
        var handler = new Handler
        {
            Route = url => url switch
            {
                var u when u.Contains("/items/bulk") =>
                    (HttpStatusCode.Gone, "{}"),
                var u when u.EndsWith("/items/MLB1") =>
                    (HttpStatusCode.OK, ItemJson("MLB1")),
                _ => (HttpStatusCode.Gone, "{}"),
            },
        };
        var service = Create(handler);

        var items = await service.GetItemsAsync(
            Guid.CreateVersion7(), ["MLB1", "MLB2"]);

        var item = Assert.Single(items);
        Assert.Equal("MLB1", item.MlId);
    }

    [Fact]
    public async Task FetchQuestionsReconcilesAnswered()
    {
        static string Questions(string status) =>
            "{\"questions\":[" +
            "{\"id\":1,\"item_id\":\"MLB1\",\"text\":\"Serve?\" ," +
            "\"status\":\"" + status + "\"," +
            "\"date_created\":\"2026-12-23T13:17:00.000Z\"," +
            "\"from\":{\"id\":9,\"nickname\":\"comprador\"}}," +
            "{\"id\":2,\"item_id\":\"MLB1\",\"text\":\"Tem estoque?\" ," +
            "\"status\":\"UNANSWERED\"," +
            "\"date_created\":\"2026-12-23T13:18:00.000Z\"," +
            "\"from\":{\"id\":9,\"nickname\":\"comprador\"}}]}";
        var handler = new Handler
        {
            Route = url => url.Contains("status=ANSWERED")
                ? (HttpStatusCode.OK, Questions("ANSWERED"))
                : (HttpStatusCode.OK, Questions("UNANSWERED")),
        };
        var service = Create(handler);
        var companyId = Guid.CreateVersion7();
        var ad = new SyncAdRow(
            Guid.CreateVersion7(), companyId, "Produto", "MLB1",
            "publicado", 10m, "novo", "", false, 0, 0,
            DateTime.UtcNow, DateTime.UtcNow);

        var questions = await service.FetchQuestionsAsync(
            companyId, [ad]);

        Assert.Equal(2, questions.Count);
        Assert.Equal("answered",
            questions.Single(q => q.MlQuestionId == "1").Status);
        Assert.Equal("pending",
            questions.Single(q => q.MlQuestionId == "2").Status);
        Assert.Contains(handler.Calls,
            c => c.Contains("status=UNANSWERED"));
        Assert.Contains(handler.Calls,
            c => c.Contains("status=ANSWERED"));
    }

    [Fact]
    public async Task AnswerQuestionSkipsWhenAlreadyAnswered()
    {
        var handler = new Handler
        {
            Route = url => url.Contains("/questions/123")
                ? (HttpStatusCode.OK,
                    "{\"id\":123,\"item_id\":\"MLB1\",\"text\":\"Serve?\"," +
                    "\"status\":\"ANSWERED\"," +
                    "\"date_created\":\"2026-12-23T13:17:00.000Z\"," +
                    "\"from\":{\"id\":9,\"nickname\":\"comprador\"}}")
                : (HttpStatusCode.OK, "{}"),
        };
        var service = Create(handler);

        await service.AnswerQuestionAsync(
            Guid.CreateVersion7(), "123", "Sim, serve.");

        Assert.DoesNotContain(handler.Calls,
            c => c.Contains("/answers"));
    }

    [Fact]
    public async Task ListSellerItemIdsFallsBackToOffsetOnScan410()
    {
        var handler = new Handler
        {
            Route = url => url switch
            {
                var u when u.Contains("/users/me") =>
                    (HttpStatusCode.OK, "{\"id\":7}"),
                var u when u.Contains("search_type=scan") =>
                    (HttpStatusCode.Gone, "{}"),
                var u when u.Contains("offset=0") =>
                    (HttpStatusCode.OK,
                        "{\"results\":[\"MLB1\"]," +
                        "\"paging\":{\"total\":1,\"offset\":0,\"limit\":100}}"),
                _ => (HttpStatusCode.OK, "{\"results\":[]}"),
            },
        };
        var service = Create(handler);

        var ids = await service.ListSellerItemIdsAsync(
            Guid.CreateVersion7());

        Assert.Equal(["MLB1"], ids);
    }

    [Fact]
    public async Task AnswerQuestionAcceptsEmptySuccessBody()
    {
        var handler = new Handler
        {
            Route = url => url.Contains("/answers")
                ? (HttpStatusCode.Created, "")
                : (HttpStatusCode.OK,
                    "{\"id\":123,\"item_id\":\"MLB1\",\"text\":\"Serve?\"," +
                    "\"status\":\"UNANSWERED\"," +
                    "\"date_created\":\"2026-12-23T13:17:00.000Z\"," +
                    "\"from\":{\"id\":9,\"nickname\":\"comprador\"}}"),
        };
        var service = Create(handler);

        await service.AnswerQuestionAsync(
            Guid.CreateVersion7(), "123", "Sim, serve.");

        Assert.Contains(handler.Calls, c => c.Contains("/answers"));
    }

    [Fact]
    public async Task AnswerQuestionReconcilesWhenMlAlreadyAnswered()
    {
        var reads = 0;
        var handler = new Handler
        {
            Route = url =>
            {
                if (url.Contains("/answers"))
                    return (HttpStatusCode.BadRequest,
                        "{\"message\":\"already answered\"}");
                reads++;
                var status = reads == 1 ? "UNANSWERED" : "ANSWERED";
                return (HttpStatusCode.OK,
                    "{\"id\":123,\"item_id\":\"MLB1\",\"text\":\"Serve?\"," +
                    "\"status\":\"" + status + "\"," +
                    "\"date_created\":\"2026-12-23T13:17:00.000Z\"," +
                    "\"from\":{\"id\":9,\"nickname\":\"comprador\"}}");
            },
        };
        var service = Create(handler);

        await service.AnswerQuestionAsync(
            Guid.CreateVersion7(), "123", "Sim, serve.");
    }

    [Fact]
    public async Task FetchQuestionsCarriesMlAnswerText()
    {
        var handler = new Handler
        {
            Route = url => url.Contains("status=ANSWERED")
                ? (HttpStatusCode.OK,
                    "{\"questions\":[{\"id\":1,\"item_id\":\"MLB1\"," +
                    "\"text\":\"Serve?\",\"status\":\"ANSWERED\"," +
                    "\"date_created\":\"2026-12-23T13:17:00.000Z\"," +
                    "\"from\":{\"id\":9,\"nickname\":\"comprador\"}," +
                    "\"answer\":{\"text\":\"Sim, serve.\"," +
                    "\"date_created\":\"2026-12-23T13:20:00.000Z\"}}]}")
                : (HttpStatusCode.OK, "{\"questions\":[]}"),
        };
        var service = Create(handler);
        var companyId = Guid.CreateVersion7();
        var ad = new SyncAdRow(
            Guid.CreateVersion7(), companyId, "Produto", "MLB1",
            "publicado", 10m, "novo", "", false, 0, 0,
            DateTime.UtcNow, DateTime.UtcNow);

        var questions = await service.FetchQuestionsAsync(
            companyId, [ad]);

        var question = Assert.Single(questions);
        Assert.Equal("answered", question.Status);
        Assert.Equal("Sim, serve.", question.AnswerText);
        Assert.NotNull(question.AnsweredAt);
    }

    [Fact]
    public async Task GetItemsSumsVariationStockWhenItemStockIsZero()
    {
        var json = "{\"id\":\"MLB1\",\"family_name\":\"Farol\"," +
            "\"price\":10,\"available_quantity\":0," +
            "\"status\":\"active\",\"condition\":\"new\"," +
            "\"sold_quantity\":0,\"seller_id\":7," +
            "\"variations\":[{\"available_quantity\":2}]}";
        var handler = new Handler
        {
            Route = url => url.Contains("/items/bulk?ids=MLB1")
                ? (HttpStatusCode.OK,
                    "[{\"code\":200,\"body\":" + json + "}]")
                : (HttpStatusCode.Gone, "{}"),
        };
        var items = await Create(handler).GetItemsAsync(
            Guid.CreateVersion7(), ["MLB1"]);
        var item = Assert.Single(items);
        Assert.Equal(2, item.Stock);
        Assert.Equal("Farol", item.Title);
    }
}
