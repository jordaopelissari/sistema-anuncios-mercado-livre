using System.Net;
using System.Text;
using System.Text.Json;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;
using FarolMl.Service.ExternalServices.MercadoLivre;
using FarolMl.Service.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FarolMl.Tests;

public sealed class PostSaleTests
{
    private static readonly Guid CompanyId = Guid.CreateVersion7();
    private const long SellerId = 111;
    private const long BuyerId = 222;
    private const long AgentId = 999;

    private static PostSaleConversationDto Conversation(
        long recipient = AgentId) => new(
        Guid.CreateVersion7(), CompanyId, "pack-1", "order-1",
        BuyerId, "comprador", recipient, "Farol dianteiro",
        "MLB123", "paid", "delivered", "", null, 1,
        DateTime.UtcNow, "Oi", "buyer",
        DateTime.UtcNow, DateTime.UtcNow);

    private static (PostSaleService Service,
        FakePostSaleRepository Repository,
        FakeIntegrationService Integration,
        FakeOutboxService Outbox) BuildService(
        PostSaleConversationDto conversation)
    {
        var repository = new FakePostSaleRepository();
        repository.Conversations[conversation.Id] = conversation;
        var integration = new FakeIntegrationService { IsLocal = false };
        var outbox = new FakeOutboxService();
        var connections = new FakeMlConnectionRepository
        {
            Connection = new MlConnectionDto
            {
                CompanyId = CompanyId,
                MlUserId = SellerId,
                Status = "connected",
            },
        };
        var service = new PostSaleService(
            repository, integration, outbox, connections,
            NullLogger<PostSaleService>.Instance);
        return (service, repository, integration, outbox);
    }

    [Fact]
    public void RulesEnforceLimitModerationPackAndAgentDirection()
    {
        Assert.Equal(
            new string('a', 350),
            PostSaleMessageRules.ValidateText(new string('a', 350)));
        Assert.Throws<AppException>(() =>
            PostSaleMessageRules.ValidateText(new string('a', 351)));
        Assert.Throws<AppException>(() =>
            PostSaleMessageRules.ValidateText(
                "Me chama em https://exemplo.com"));
        Assert.Throws<AppException>(() =>
            PostSaleMessageRules.ValidateText(
                "Meu e-mail é loja@exemplo.com"));
        Assert.Throws<AppException>(() =>
            PostSaleMessageRules.ValidateText("   "));
        Assert.Equal(
            "order-1",
            PostSaleMessageRules.PackIdOrOrderId("", "order-1"));
        Assert.Equal(
            "order-1",
            PostSaleMessageRules.PackIdOrOrderId("0", "order-1"));
        Assert.Equal(
            "pack-1",
            PostSaleMessageRules.PackIdOrOrderId("pack-1", "order-1"));
        Assert.Equal(
            "agent",
            PostSaleMessageRules.Direction(AgentId, SellerId, BuyerId));
        Assert.Equal(
            "buyer",
            PostSaleMessageRules.Direction(BuyerId, SellerId, BuyerId));
        Assert.Equal(
            AgentId,
            PostSaleMessageRules.RecipientForReply(AgentId, BuyerId));
    }

    [Fact]
    public async Task SendQueuesForHumanReviewedTextToAgentRecipient()
    {
        var conversation = Conversation();
        var (service, repository, integration, outbox) =
            BuildService(conversation);

        var message = await service.SendAsync(
            conversation.Id, "jordao",
            new SendPostSaleMessageDto
            {
                CompanyId = CompanyId,
                Text = "Olá! Seu pedido já foi entregue?",
            },
            [CompanyId]);

        Assert.Equal("queued", message.SyncStatus);
        Assert.Equal("", message.MlMessageId);
        Assert.Empty(integration.SentPostSale);
        var payload = Assert.Single(outbox.PostSaleEnqueued);
        Assert.Equal(AgentId, payload.RecipientUserId);
        Assert.Equal(SellerId, payload.SellerId);
        Assert.Equal("pack-1", payload.PackId);
        Assert.Equal(
            "queued",
            repository.Messages[message.Id].SyncStatus);
    }

    [Fact]
    public async Task SendRejectsOtherStoreAndUnknownRecipient()
    {
        var conversation = Conversation(recipient: 0) with
        {
            BuyerId = 0,
        };
        var (service, _, _, outbox) = BuildService(conversation);

        var notFound = await Assert.ThrowsAsync<AppException>(() =>
            service.SendAsync(
                conversation.Id, "jordao",
                new SendPostSaleMessageDto
                {
                    CompanyId = CompanyId,
                    Text = "Olá!",
                },
                [Guid.CreateVersion7()]));
        Assert.Equal(404, notFound.StatusCode);

        await Assert.ThrowsAsync<AppException>(() =>
            service.SendAsync(
                conversation.Id, "jordao",
                new SendPostSaleMessageDto
                {
                    CompanyId = CompanyId,
                    Text = "Olá!",
                },
                [CompanyId]));
        Assert.Empty(outbox.PostSaleEnqueued);
    }

    [Fact]
    public async Task RetryOnlyFailedMessage()
    {
        var conversation = Conversation();
        var (service, repository, _, outbox) =
            BuildService(conversation);
        var queued = new PostSaleMessageDto(
            Guid.CreateVersion7(), CompanyId, conversation.Id, "",
            "seller", SellerId, AgentId, "Oi", "queued", "",
            "jordao", null, DateTime.UtcNow, DateTime.UtcNow);
        repository.Messages[queued.Id] = queued;

        await Assert.ThrowsAsync<AppException>(() =>
            service.RetryAsync(queued.Id, CompanyId, "jordao", [CompanyId]));

        repository.Messages[queued.Id] = queued with
        {
            SyncStatus = "failed",
            SyncMessage = "403",
        };
        var retried = await service.RetryAsync(
            queued.Id, CompanyId, "jordao", [CompanyId]);
        Assert.Equal("queued", retried.SyncStatus);
        Assert.Single(outbox.PostSaleEnqueued);
    }

    [Fact]
    public async Task SyncDiscoversOrdersUnreadAndAgentRecipient()
    {
        var conversation = Conversation(recipient: BuyerId);
        var (service, repository, integration, _) =
            BuildService(conversation);
        integration.PostSaleOrders.AddRange(
        [
            new PostSaleOrderSnapshot(
                "order-1", "pack-1", BuyerId, "comprador",
                "Farol dianteiro", "MLB123", "paid", "delivered",
                "", DateTime.UtcNow),
            new PostSaleOrderSnapshot(
                "order-2", "pack-1", BuyerId, "comprador",
                "Outro item", "MLB124", "paid", "delivered",
                "", DateTime.UtcNow),
        ]);
        integration.PostSaleUnread.Add(
            new PostSaleUnreadSnapshot("pack-1", SellerId, 2));
        integration.PostSaleMessages.Add(
            new PostSaleMessageSnapshot(
                "ml-1", AgentId, SellerId,
                "O comprador pergunta do prazo.", "unread",
                DateTime.UtcNow, "pack-1"));

        await service.SyncCompanyAsync(CompanyId);

        var stored = Assert.Single(repository.Conversations.Values);
        Assert.Equal(2, stored.UnreadCount);
        Assert.Equal(AgentId, stored.RecipientUserId);
        var message = Assert.Single(repository.Messages.Values);
        Assert.Equal("agent", message.Direction);
    }

    private sealed class FakeOutboxRepository : IMlOutboxRepository
    {
        public List<MlOutboxCommandDto> Commands { get; } = [];
        public int Completed { get; private set; }
        public List<bool> DeadFailures { get; } = [];

        public Task<bool> InsertCommandAsync(
            MlOutboxCommandDto command, CancellationToken ct = default)
        {
            Commands.Add(command);
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<MlOutboxCommandDto>>
            ClaimCommandsAsync(
                int limit, DateTime now,
                CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<MlOutboxCommandDto>>(
                Commands);

        public Task<IReadOnlyList<OutboxCommandStatusDto>>
            ListRecentAsync(
                int limit, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<OutboxCommandStatusDto>>([]);

        public Task CompleteCommandAsync(
            Guid id, DateTime now, CancellationToken ct = default)
        {
            Completed++;
            return Task.CompletedTask;
        }

        public Task FailCommandAsync(
            Guid id, string error, DateTime nextAttemptAt, bool dead,
            CancellationToken ct = default)
        {
            DeadFailures.Add(dead);
            return Task.CompletedTask;
        }
    }

    private static (MercadoLivreOutboxService Service,
        FakePostSaleRepository Repository,
        FakeIntegrationService Integration,
        PostSaleMessageDto Message) BuildOutbox(
        int maxAttempts, Exception? sendError = null)
    {
        var conversation = Conversation();
        var repository = new FakePostSaleRepository();
        repository.Conversations[conversation.Id] = conversation;
        var message = new PostSaleMessageDto(
            Guid.CreateVersion7(), CompanyId, conversation.Id, "",
            "seller", SellerId, AgentId, "Olá!", "queued", "",
            "jordao", null, DateTime.UtcNow, DateTime.UtcNow);
        repository.Messages[message.Id] = message;
        var integration = new FakeIntegrationService
        {
            IsLocal = false,
            SendPostSaleError = sendError,
        };
        var payload = new SendPostSaleMessageCommandPayload(
            Guid.CreateVersion7(), message.Id, conversation.Id,
            "pack-1", SellerId, AgentId, "Olá!", "jordao");
        var outboxRepository = new FakeOutboxRepository();
        outboxRepository.Commands.Add(new MlOutboxCommandDto
        {
            Id = Guid.CreateVersion7(),
            CompanyId = CompanyId,
            AggregateType = "post_sale_message",
            AggregateId = message.Id,
            CommandType = "send_post_sale_message",
            IdempotencyKey = "send_post_sale_message:test",
            Payload = JsonSerializer.Serialize(payload),
            Status = "pending",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            NextAttemptAt = DateTime.UtcNow,
        });
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["MercadoLivre:OutboxMaxAttempts"] =
                    maxAttempts.ToString(),
            })
            .Build();
        var service = new MercadoLivreOutboxService(
            outboxRepository, new FakeAdRepository(),
            new FakeMercadoLivreRepository(), repository, integration,
            new FakeMlConnectionRepository(), config,
            NullLogger<MercadoLivreOutboxService>.Instance);
        return (service, repository, integration, message);
    }

    [Fact]
    public async Task OutboxMarksSentOnlyAfterMlAccepts()
    {
        var (service, repository, integration, message) =
            BuildOutbox(maxAttempts: 5);

        await service.ProcessCommandsAsync();

        var stored = repository.Messages[message.Id];
        Assert.Equal("sent", stored.SyncStatus);
        Assert.Equal("ml-sent-1", stored.MlMessageId);
        Assert.Equal(AgentId, Assert.Single(
            integration.SentPostSale).Recipient);
    }

    [Fact]
    public async Task OutboxKeepsQueuedOn403ThenFailsWhenDead()
    {
        var error = new AppException(
            "Mercado Livre recusou o envio da mensagem " +
            "pós-venda (403). Pode ser permissão de Comunicações.");
        var (retryService, retryRepository, _, retryMessage) =
            BuildOutbox(maxAttempts: 5, sendError: error);
        await retryService.ProcessCommandsAsync();
        Assert.Equal(
            "queued",
            retryRepository.Messages[retryMessage.Id].SyncStatus);
        Assert.Contains(
            "403",
            retryRepository.Messages[retryMessage.Id].SyncMessage);

        var (deadService, deadRepository, _, deadMessage) =
            BuildOutbox(maxAttempts: 1, sendError: error);
        await deadService.ProcessCommandsAsync();
        Assert.Equal(
            "failed",
            deadRepository.Messages[deadMessage.Id].SyncStatus);
        Assert.Contains(
            "Reenviar",
            deadRepository.Messages[deadMessage.Id].SyncMessage);
    }

    private sealed class FakeTokens : IMercadoLivreTokenService
    {
        public string ClientId => "app-id";
        public string ClientSecret => "app-secret";
        public string RedirectUri => "https://example.com/callback";
        public string ApiBaseUrl => "https://api.example.com";
        public string AuthBaseUrl => "https://auth.example.com";
        public void EnsureConfigured() { }

        public Task<(string AccessToken, string RefreshToken,
            int ExpiresIn, string Scope, long UserId)>
            RequestTokenAsync(
                Dictionary<string, string> form,
                CancellationToken ct = default) =>
            Task.FromResult(("app-token", "", 21600, "", 0L));

        public Task<string> GetSellerTokenAsync(
            Guid companyId, CancellationToken ct = default) =>
            Task.FromResult("seller-token");

        public void Invalidate(Guid companyId) { }
    }

    private sealed class StubHandler(
        HttpStatusCode status, string body) : HttpMessageHandler
    {
        public string Url { get; private set; } = "";
        public string Method { get; private set; } = "";
        public string RequestBody { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken ct)
        {
            Url = request.RequestUri?.ToString() ?? "";
            Method = request.Method.Method;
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

    private sealed class StubFactory(HttpMessageHandler handler)
        : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler);
    }

    private sealed class FakeFiles : IFileRepository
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

    private static MercadoLivreApiIntegrationService Api(
        StubHandler handler) => new(
        new StubFactory(handler),
        new ConfigurationBuilder().Build(),
        new FakeTokens(), new FakeFiles(),
        NullLogger<MercadoLivreApiIntegrationService>.Instance);

    [Fact]
    public async Task ApiParsesPackMessagesAndUnreadResource()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """
            {"messages":[
              {"id":"m2","from":{"user_id":111},
               "to":{"user_id":999},"text":"Resposta",
               "date_created":"2026-12-23T12:00:00.000-03:00",
               "status":"read"},
              {"id":"m1","from":{"user_id":999},
               "to":{"user_id":111},"text":"Pergunta do comprador",
               "date_created":"2026-12-23T11:00:00.000-03:00",
               "status":"unread"}
            ]}
            """);
        var messages = await Api(handler).GetPostSaleMessagesAsync(
            CompanyId, "pack-1", SellerId);
        Assert.Contains(
            "/messages/packs/pack-1/sellers/111?tag=post_sale",
            handler.Url);
        Assert.Equal(["m1", "m2"],
            messages.Select(message => message.MlMessageId));
        Assert.Equal(AgentId, messages[0].SenderUserId);

        var unreadHandler = new StubHandler(HttpStatusCode.OK, """
            {"results":[
              {"resource":"/packs/pack-9/sellers/111",
               "count_unread":3}
            ]}
            """);
        var unread = await Api(unreadHandler).GetUnreadPostSaleAsync(
            CompanyId, SellerId);
        var item = Assert.Single(unread);
        Assert.Equal("pack-9", item.PackId);
        Assert.Equal(3, item.UnreadCount);
    }

    [Fact]
    public async Task ApiSendsFromSellerToRecipientAndHonest403()
    {
        var handler = new StubHandler(HttpStatusCode.Created, """
            {"id":"m9","from":{"user_id":111},
             "to":{"user_id":999},"text":"Olá!",
             "date_created":"2026-12-23T12:00:00.000-03:00"}
            """);
        var sent = await Api(handler).SendPostSaleMessageAsync(
            CompanyId, "pack-1", SellerId, AgentId, "Olá!");
        Assert.Equal("POST", handler.Method);
        Assert.Contains("tag=post_sale", handler.Url);
        using var payload = JsonDocument.Parse(handler.RequestBody);
        Assert.Equal(
            SellerId,
            payload.RootElement.GetProperty("from")
                .GetProperty("user_id").GetInt64());
        Assert.Equal(
            AgentId,
            payload.RootElement.GetProperty("to")
                .GetProperty("user_id").GetInt64());
        Assert.Equal("m9", sent.MlMessageId);

        var forbidden = new StubHandler(
            HttpStatusCode.Forbidden,
            """{"message":"forbidden"}""");
        var error = await Assert.ThrowsAsync<AppException>(() =>
            Api(forbidden).SendPostSaleMessageAsync(
                CompanyId, "pack-1", SellerId, AgentId, "Olá!"));
        Assert.Contains("403", error.Message);
        Assert.Contains("Comunicações", error.Message);
    }

    [Fact]
    public async Task ApiRecentOrdersAndDispatchCarryPackAndBuyer()
    {
        const string orders = """
            {"results":[
              {"id":5001,"pack_id":null,"status":"paid",
               "date_closed":"2026-12-20T10:00:00.000-03:00",
               "buyer":{"id":222,"nickname":"comprador"},
               "shipping":{"id":7001,"status":"delivered"},
               "order_items":[{"quantity":1,"unit_price":100,
                 "item":{"id":"MLB123","title":"Farol"}}]}
            ]}
            """;
        var recent = await Api(
                new StubHandler(HttpStatusCode.OK, orders))
            .GetRecentOrdersForPostSaleAsync(CompanyId, SellerId);
        var order = Assert.Single(recent);
        Assert.Equal("5001", order.PackId);
        Assert.Equal(BuyerId, order.BuyerId);

        const string dispatchOrders = """
            {"results":[
              {"id":5002,"pack_id":6002,"status":"paid",
               "date_closed":"2026-12-23T10:00:00.000-03:00",
               "buyer":{"id":222,"nickname":"comprador"},
               "shipping":{"id":0,"status":"ready_to_ship"},
               "order_items":[{"quantity":2,"unit_price":50,
                 "item":{"id":"MLB123","title":"Farol",
                         "seller_sku":"SKU1"}}]}
            ]}
            """;
        var dispatch = await Api(
                new StubHandler(HttpStatusCode.OK, dispatchOrders))
            .GetDispatchTodayAsync(CompanyId, SellerId);
        var item = Assert.Single(dispatch);
        Assert.Equal("6002", item.PackId);
        Assert.Equal(BuyerId, item.BuyerId);
    }

    [Fact]
    public void SchemaAndProceduresDefinePostSaleTables()
    {
        var root = FindRepoRoot();
        var schema = File.ReadAllText(
            Path.Combine(root, "database", "schema.sql"));
        var procedures = File.ReadAllText(
            Path.Combine(root, "database", "procedures.sql"));
        Assert.Contains("post_sale_conversations", schema);
        Assert.Contains("post_sale_messages", schema);
        Assert.Contains(
            "ix_post_sale_messages_company_ml_id", schema);
        foreach (var name in new[]
                 {
                     "sp_post_sale_conversation_upsert",
                     "sp_post_sale_conversations_list",
                     "sp_post_sale_messages_list",
                     "sp_post_sale_message_upsert_ml",
                     "sp_post_sale_message_create_local",
                     "sp_post_sale_message_sync_set",
                     "sp_post_sale_conversation_mark_read",
                     "sp_post_sale_conversation_unread_set",
                 })
            Assert.Contains(name, procedures);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null
               && !File.Exists(Path.Combine(
                   dir.FullName, "database", "schema.sql")))
            dir = dir.Parent;
        return dir?.FullName
            ?? throw new InvalidOperationException(
                "database/schema.sql não encontrado.");
    }
}
