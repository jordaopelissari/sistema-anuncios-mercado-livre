using System.Net;
using System.Security.Cryptography;
using System.Text;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;
using FarolMl.Service.ExternalServices.MercadoPago;
using FarolMl.Service.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FarolMl.Tests;

public sealed class MercadoPagoGatewayTests
{
    private sealed class FakePayments : IPaymentCheckoutRepository
    {
        public List<PaymentCheckoutDto> Checkouts { get; } = [];
        public List<MercadoPagoPaymentDto> Transactions { get; } = [];
        public List<string> WebhookResults { get; } = [];

        public Task CreateCheckoutAsync(
            PaymentCheckoutDto checkout, CancellationToken ct = default)
        {
            Checkouts.Add(checkout);
            return Task.CompletedTask;
        }

        public Task SetPreferenceAsync(
            Guid id, string preferenceId, string initPoint,
            DateTimeOffset now, CancellationToken ct = default)
        {
            var checkout = Checkouts.Single(c => c.Id == id);
            checkout.PreferenceId = preferenceId;
            checkout.InitPoint = initPoint;
            return Task.CompletedTask;
        }

        public Task SetCheckoutStatusAsync(
            Guid id, string status, DateTimeOffset now,
            CancellationToken ct = default)
        {
            Checkouts.Single(c => c.Id == id).Status = status;
            return Task.CompletedTask;
        }

        public Task<PaymentCheckoutDto?> GetOpenCheckoutAsync(
            string email, string plan, decimal amount, string currency,
            DateTimeOffset now, CancellationToken ct = default) =>
            Task.FromResult(Checkouts.LastOrDefault(c =>
                c.Email == email && c.Plan == plan
                && c.Amount == amount && c.Currency == currency
                && c.Status == "pending" && c.PreferenceId.Length > 0
                && c.ExpiresAt > now));

        public Task<PaymentCheckoutDto?> GetCheckoutByExternalReferenceAsync(
            string externalReference, CancellationToken ct = default) =>
            Task.FromResult(Checkouts.FirstOrDefault(
                c => c.ExternalReference == externalReference));

        public Task<PaymentCheckoutDto?> GetPaidCheckoutAsync(
            string email, string plan, CancellationToken ct = default) =>
            Task.FromResult(Checkouts.LastOrDefault(c =>
                c.Email == email && c.Plan == plan
                && c.Status == "paid" && c.ConsumedAt is null));

        public Task<PaymentCheckoutDto?> ClaimReconciliationAsync(
            string email, string plan, DateTimeOffset now,
            CancellationToken ct = default) =>
            Task.FromResult(Checkouts.LastOrDefault(c =>
                c.Email == email && c.Plan == plan
                && c.Status == "pending"));

        public Task UpsertTransactionAsync(
            MercadoPagoPaymentDto payment, Guid? checkoutId,
            string email, string plan, DateTimeOffset now,
            CancellationToken ct = default)
        {
            Transactions.RemoveAll(
                t => t.ProviderPaymentId == payment.ProviderPaymentId);
            Transactions.Add(payment);
            var checkout = Checkouts.FirstOrDefault(c => c.Id == checkoutId);
            if (checkout is not null && checkout.ConsumedAt is null)
            {
                var approved = Transactions.Any(t =>
                    t.ExternalReference == checkout.ExternalReference
                    && t.Status == "approved"
                    && t.Currency == checkout.Currency
                    && t.Amount >= checkout.Amount);
                checkout.Status = approved ? "paid" : "pending";
                if (approved) checkout.PaidAt ??= now;
            }
            return Task.CompletedTask;
        }

        public Task<bool> ConsumePaidCheckoutAsync(
            string email, string plan, DateTimeOffset now,
            CancellationToken ct = default)
        {
            var checkout = Checkouts.LastOrDefault(c =>
                c.Email == email && c.Plan == plan
                && c.Status == "paid" && c.ConsumedAt is null);
            if (checkout is null) return Task.FromResult(false);
            checkout.Status = "consumed";
            checkout.ConsumedAt = now;
            return Task.FromResult(true);
        }

        public Task RecordWebhookEventAsync(
            string requestId, string providerPaymentId, string action,
            string result, DateTimeOffset now,
            CancellationToken ct = default)
        {
            WebhookResults.Add(result);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeGateway : IMercadoPagoGatewayService
    {
        public int Preferences { get; private set; }
        public MercadoPagoPaymentDto Payment { get; set; } = new(
            "123", "", "approved", "accredited", 99m, "BRL",
            "cliente@loja.com.br", DateTimeOffset.UtcNow);
        public List<MercadoPagoPaymentDto> SearchResults { get; } = [];

        public Task<MercadoPagoPreferenceDto> CreatePreferenceAsync(
            PaymentCheckoutDto checkout, CancellationToken ct = default)
        {
            Preferences++;
            return Task.FromResult(new MercadoPagoPreferenceDto(
                "pref-1", "https://www.mercadopago.com.br/checkout/pref-1"));
        }

        public Task<MercadoPagoPaymentDto> GetPaymentAsync(
            string providerPaymentId, CancellationToken ct = default) =>
            Task.FromResult(Payment with
            {
                ProviderPaymentId = providerPaymentId,
            });

        public Task<IReadOnlyList<MercadoPagoPaymentDto>>
            SearchPaymentsByExternalReferenceAsync(
                string externalReference,
                CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<MercadoPagoPaymentDto>>(
                SearchResults);
    }

    private sealed class FakeHttpFactory(HttpMessageHandler handler)
        : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler);
    }

    private sealed class RecordingHandler(string payload)
        : HttpMessageHandler
    {
        public string Authorization { get; private set; } = "";
        public string IdempotencyKey { get; private set; } = "";
        public string Body { get; private set; } = "";
        public string Url { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken ct)
        {
            Authorization = request.Headers.Authorization?.ToString() ?? "";
            IdempotencyKey = request.Headers
                .TryGetValues("X-Idempotency-Key", out var values)
                ? string.Join(",", values)
                : "";
            Url = request.RequestUri?.ToString() ?? "";
            Body = request.Content is null
                ? ""
                : await request.Content.ReadAsStringAsync(ct);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    payload, Encoding.UTF8, "application/json"),
            };
        }
    }

    private static IConfiguration Config(
        Dictionary<string, string?>? overrides = null)
    {
        var values = new Dictionary<string, string?>
        {
            ["MercadoLivre:UseLocalIntegration"] = "false",
            ["Signup:AllowUnverifiedPayment"] = "false",
            ["Signup:PaymentGatewayEnabled"] = "true",
            ["MercadoPago:Enabled"] = "true",
            ["MercadoPago:AccessToken"] = "test-access-token-value",
            ["MercadoPago:WebhookSecret"] = "test-webhook-secret-value",
            ["MercadoPago:NotificationUrl"] =
                "https://api.farolml.com.br/api/v1/payments/mercadopago/webhook",
            ["MercadoPago:SuccessUrl"] =
                "https://www.farolml.com.br/?payment=success",
            ["MercadoPago:PendingUrl"] =
                "https://www.farolml.com.br/?payment=pending",
            ["MercadoPago:FailureUrl"] =
                "https://www.farolml.com.br/?payment=failure",
        };
        if (overrides is not null)
            foreach (var pair in overrides)
                values[pair.Key] = pair.Value;
        return new ConfigurationBuilder()
            .AddInMemoryCollection(values).Build();
    }

    private static string Signature(
        string secret, string requestId, string dataId, long ts)
    {
        var manifest = $"id:{dataId.ToLowerInvariant()};" +
            $"request-id:{requestId};ts:{ts};";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = Convert.ToHexString(
            hmac.ComputeHash(Encoding.UTF8.GetBytes(manifest)))
            .ToLowerInvariant();
        return $"ts={ts},v1={hash}";
    }

    [Fact]
    public void SettingsFailClosedWithoutSecretsOrFlags()
    {
        Assert.False(MercadoPagoSettings.From(Config(new()
        {
            ["MercadoPago:AccessToken"] = "",
        })).IsReady);
        Assert.False(MercadoPagoSettings.From(Config(new()
        {
            ["MercadoPago:WebhookSecret"] = "",
        })).IsReady);
        Assert.False(MercadoPagoSettings.From(Config(new()
        {
            ["MercadoPago:Enabled"] = "false",
        })).IsReady);
        Assert.False(MercadoPagoSettings.From(Config(new()
        {
            ["Signup:PaymentGatewayEnabled"] = "false",
        })).IsReady);
        Assert.True(MercadoPagoSettings.From(Config()).IsReady);
        Assert.Equal(49m, MercadoPagoSettings.From(Config())
            .PriceFor("basic"));
        Assert.Equal(199m, MercadoPagoSettings.From(Config())
            .PriceFor("complete"));
    }

    [Fact]
    public async Task CheckoutIsCreatedOnceAndReusedWhileOpen()
    {
        var payments = new FakePayments();
        var gateway = new FakeGateway();
        var service = new PaymentCheckoutService(
            payments, gateway, Config());

        var first = await service.CreateCheckoutAsync(
            "Cliente@Loja.com.br", "medium");
        var second = await service.CreateCheckoutAsync(
            "cliente@loja.com.br", "medium");

        Assert.Equal("pending", first.Status);
        Assert.Equal(99m, first.Amount);
        Assert.StartsWith("farolml-", first.ExternalReference);
        Assert.Equal(first.ExternalReference, second.ExternalReference);
        Assert.Equal(first.CheckoutUrl, second.CheckoutUrl);
        Assert.Equal(1, gateway.Preferences);
        Assert.Single(payments.Checkouts);
    }

    [Fact]
    public async Task CheckoutRefusedWhenGatewayOff()
    {
        var service = new PaymentCheckoutService(
            new FakePayments(), new FakeGateway(),
            Config(new() { ["MercadoPago:Enabled"] = "false" }));
        var error = await Assert.ThrowsAsync<AppException>(
            () => service.CreateCheckoutAsync(
                "cliente@loja.com.br", "basic"));
        Assert.Equal("payment_not_available", error.Code);
        Assert.Equal(503, error.StatusCode);
    }

    [Fact]
    public async Task VerifyOnlyAfterApprovedPaymentWithFullAmount()
    {
        var payments = new FakePayments();
        var gateway = new FakeGateway();
        var config = Config();
        var checkout = await new PaymentCheckoutService(
            payments, gateway, config)
            .CreateCheckoutAsync("cliente@loja.com.br", "medium");
        var verify = new ConfigurablePaymentVerificationService(
            payments, gateway,
            new PaymentReconciliationService(payments), config,
            NullLogger<ConfigurablePaymentVerificationService>.Instance);

        Assert.False((await verify.VerifyAsync(
            "cliente@loja.com.br", "medium")).Paid);

        gateway.SearchResults.Add(new MercadoPagoPaymentDto(
            "pay-1", checkout.ExternalReference, "approved",
            "accredited", 50m, "BRL", "cliente@loja.com.br",
            DateTimeOffset.UtcNow));
        Assert.False((await verify.VerifyAsync(
            "cliente@loja.com.br", "medium")).Paid);

        gateway.SearchResults[0] = gateway.SearchResults[0] with
        {
            Amount = 99m,
        };
        Assert.True((await verify.VerifyAsync(
            "cliente@loja.com.br", "medium")).Paid);
        Assert.False((await verify.VerifyAsync(
            "outro@loja.com.br", "medium")).Paid);
        Assert.False((await verify.VerifyAsync(
            "cliente@loja.com.br", "basic")).Paid);

        await verify.ConsumeAsync("cliente@loja.com.br", "medium");
        gateway.SearchResults.Clear();
        Assert.False((await verify.VerifyAsync(
            "cliente@loja.com.br", "medium")).Paid);
    }

    [Fact]
    public async Task WebhookValidatesSignatureAndConsultsPayment()
    {
        var payments = new FakePayments();
        var gateway = new FakeGateway();
        var config = Config();
        var checkout = await new PaymentCheckoutService(
            payments, gateway, config)
            .CreateCheckoutAsync("cliente@loja.com.br", "medium");
        gateway.Payment = gateway.Payment with
        {
            ExternalReference = checkout.ExternalReference,
        };
        var webhook = new PaymentWebhookService(
            gateway, new PaymentReconciliationService(payments),
            payments, config);
        var payload = "{\"action\":\"payment.updated\"," +
            "\"type\":\"payment\",\"data\":{\"id\":\"123\"}}";
        var ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        var invalid = await Assert.ThrowsAsync<AppException>(
            () => webhook.HandleAsync(
                payload, "payment", "123", "ts=1,v1=bad", "req-1"));
        Assert.Equal("invalid_webhook_signature", invalid.Code);
        Assert.Empty(payments.Transactions);

        var signature = Signature(
            "test-webhook-secret-value", "req-2", "123", ts);
        var result = await webhook.HandleAsync(
            payload, "payment", "123", signature, "req-2");
        Assert.True(result.Processed);
        Assert.Equal("approved", result.Status);
        Assert.Equal("paid", payments.Checkouts[0].Status);

        var duplicate = await webhook.HandleAsync(
            payload, "payment", "123", signature, "req-2");
        Assert.Equal("approved", duplicate.Status);
        Assert.Single(payments.Transactions);
        Assert.Single(payments.Checkouts);
    }

    [Fact]
    public async Task WebhookMismatchAndOrphanNeverPay()
    {
        var payments = new FakePayments();
        var gateway = new FakeGateway();
        var config = Config();
        var checkout = await new PaymentCheckoutService(
            payments, gateway, config)
            .CreateCheckoutAsync("cliente@loja.com.br", "complete");
        var reconciliation = new PaymentReconciliationService(payments);

        var mismatch = await reconciliation.ReconcileAsync(
            new MercadoPagoPaymentDto(
                "pay-9", checkout.ExternalReference, "approved",
                "accredited", 99m, "BRL", "cliente@loja.com.br",
                DateTimeOffset.UtcNow));
        Assert.Equal("mismatch", mismatch);
        Assert.Equal("pending", payments.Checkouts[0].Status);

        var orphan = await reconciliation.ReconcileAsync(
            new MercadoPagoPaymentDto(
                "pay-10", "farolml-unknown", "approved",
                "accredited", 199m, "BRL", "cliente@loja.com.br",
                DateTimeOffset.UtcNow));
        Assert.Equal("orphan", orphan);
        Assert.Null(await payments.GetPaidCheckoutAsync(
            "cliente@loja.com.br", "complete"));
    }

    [Fact]
    public void SignatureRejectsStaleTimestamp()
    {
        var ts = DateTimeOffset.UtcNow.AddHours(-1)
            .ToUnixTimeMilliseconds();
        var signature = Signature("secret-value", "req", "123", ts);
        Assert.False(MercadoPagoWebhookSignature.IsValid(
            "secret-value", signature, "req", "123",
            DateTimeOffset.UtcNow));
    }

    [Fact]
    public async Task GatewaySendsPreferenceWithExternalReference()
    {
        var handler = new RecordingHandler(
            "{\"id\":\"pref-9\",\"init_point\":" +
            "\"https://www.mercadopago.com.br/checkout/pref-9\"}");
        var gateway = new MercadoPagoGatewayService(
            new FakeHttpFactory(handler), Config(),
            NullLogger<MercadoPagoGatewayService>.Instance);
        var checkout = new PaymentCheckoutDto
        {
            Id = Guid.CreateVersion7(),
            Email = "cliente@loja.com.br",
            Plan = "basic",
            Amount = 49m,
            Currency = "BRL",
            ExternalReference = "farolml-test-reference",
            CreatedAt = DateTimeOffset.UtcNow,
            ExpiresAt = DateTimeOffset.UtcNow.AddHours(1),
        };

        var preference = await gateway.CreatePreferenceAsync(checkout);

        Assert.Equal("pref-9", preference.PreferenceId);
        Assert.Equal("Bearer test-access-token-value",
            handler.Authorization);
        Assert.Equal("farolml-test-reference", handler.IdempotencyKey);
        Assert.Contains(
            "\"external_reference\":\"farolml-test-reference\"",
            handler.Body);
        Assert.Contains("\"unit_price\":49", handler.Body);
        Assert.Contains("source_news=webhooks", handler.Body);
        Assert.EndsWith("/checkout/preferences", handler.Url);
    }

    [Fact]
    public async Task GatewayParsesConsultedPayment()
    {
        var handler = new RecordingHandler(
            "{\"id\":987,\"external_reference\":\"farolml-x\"," +
            "\"status\":\"approved\",\"status_detail\":\"accredited\"," +
            "\"transaction_amount\":99.0,\"currency_id\":\"BRL\"," +
            "\"payer\":{\"email\":\"Cliente@Loja.com.br\"}," +
            "\"date_approved\":\"2026-12-23T12:00:00.000-03:00\"}");
        var gateway = new MercadoPagoGatewayService(
            new FakeHttpFactory(handler), Config(),
            NullLogger<MercadoPagoGatewayService>.Instance);

        var payment = await gateway.GetPaymentAsync("987");

        Assert.Equal("987", payment.ProviderPaymentId);
        Assert.Equal("approved", payment.Status);
        Assert.Equal(99m, payment.Amount);
        Assert.Equal("cliente@loja.com.br", payment.PayerEmail);
        Assert.NotNull(payment.ApprovedAt);
    }
}
