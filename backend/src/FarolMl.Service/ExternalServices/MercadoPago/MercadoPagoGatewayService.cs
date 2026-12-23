using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.ExternalServices.MercadoPago;

public sealed class MercadoPagoGatewayService(
    IHttpClientFactory httpFactory,
    IConfiguration config,
    ILogger<MercadoPagoGatewayService> log)
    : IMercadoPagoGatewayService
{
    private MercadoPagoSettings Settings =>
        MercadoPagoSettings.From(config);

    public async Task<MercadoPagoPreferenceDto> CreatePreferenceAsync(
        PaymentCheckoutDto checkout, CancellationToken ct = default)
    {
        var settings = EnsureReady();
        var notificationUrl = settings.NotificationUrl.Contains('?')
            ? settings.NotificationUrl + "&source_news=webhooks"
            : settings.NotificationUrl + "?source_news=webhooks";
        var body = new
        {
            items = new[]
            {
                new
                {
                    id = checkout.Plan,
                    title = settings.PlanTitle(checkout.Plan),
                    description = "Assinatura mensal do FarolML",
                    category_id = "services",
                    quantity = 1,
                    currency_id = checkout.Currency,
                    unit_price = checkout.Amount,
                },
            },
            payer = new { email = checkout.Email },
            external_reference = checkout.ExternalReference,
            notification_url = notificationUrl,
            back_urls = new
            {
                success = settings.SuccessUrl,
                pending = settings.PendingUrl,
                failure = settings.FailureUrl,
            },
            auto_return = "approved",
            statement_descriptor = "FAROLML",
            expires = true,
            expiration_date_from = checkout.CreatedAt
                .ToString("yyyy-MM-ddTHH:mm:ss.fffzzz",
                    CultureInfo.InvariantCulture),
            expiration_date_to = checkout.ExpiresAt
                .ToString("yyyy-MM-ddTHH:mm:ss.fffzzz",
                    CultureInfo.InvariantCulture),
            metadata = new
            {
                checkout_id = checkout.Id.ToString(),
                email = checkout.Email,
                plan = checkout.Plan,
            },
        };
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            settings.ApiBaseUrl + "/checkout/preferences");
        request.Headers.TryAddWithoutValidation(
            "X-Idempotency-Key", checkout.ExternalReference);
        request.Content = new StringContent(
            JsonSerializer.Serialize(body), Encoding.UTF8,
            "application/json");
        using var document = await SendAsync(request, settings, ct);
        var root = document.RootElement;
        var preferenceId = Text(root, "id");
        var initPoint = settings.UseSandboxInitPoint
            ? Text(root, "sandbox_init_point")
            : Text(root, "init_point");
        if (preferenceId.Length == 0 || initPoint.Length == 0)
            throw Unavailable();
        return new MercadoPagoPreferenceDto(preferenceId, initPoint);
    }

    public async Task<MercadoPagoPaymentDto> GetPaymentAsync(
        string providerPaymentId, CancellationToken ct = default)
    {
        var settings = EnsureReady();
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            settings.ApiBaseUrl + "/v1/payments/"
                + Uri.EscapeDataString(providerPaymentId));
        using var document = await SendAsync(request, settings, ct);
        return ParsePayment(document.RootElement);
    }

    public async Task<IReadOnlyList<MercadoPagoPaymentDto>>
        SearchPaymentsByExternalReferenceAsync(
            string externalReference, CancellationToken ct = default)
    {
        var settings = EnsureReady();
        var url = settings.ApiBaseUrl
            + "/v1/payments/search?external_reference="
            + Uri.EscapeDataString(externalReference)
            + "&sort=date_created&criteria=desc";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        using var document = await SendAsync(request, settings, ct);
        if (!document.RootElement.TryGetProperty("results", out var results)
            || results.ValueKind != JsonValueKind.Array)
            return [];
        return results.EnumerateArray().Select(ParsePayment).ToList();
    }

    private MercadoPagoSettings EnsureReady()
    {
        var settings = Settings;
        if (!settings.IsReady)
            throw new AppException(
                "A cobrança dos planos ainda não está liberada. " +
                "Fale com a equipe do FarolML para assinar.",
                "payment_not_available", 503);
        return settings;
    }

    private async Task<JsonDocument> SendAsync(
        HttpRequestMessage request, MercadoPagoSettings settings,
        CancellationToken ct)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer", settings.AccessToken);
        request.Headers.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/json"));
        try
        {
            var client = httpFactory.CreateClient("mercadopago");
            using var response = await client.SendAsync(request, ct);
            var payload = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
            {
                log.LogWarning(
                    "Mercado Pago recusou a chamada {Method} {Path} " +
                    "com status {StatusCode}",
                    request.Method, request.RequestUri?.AbsolutePath,
                    (int)response.StatusCode);
                throw Unavailable();
            }
            return JsonDocument.Parse(payload);
        }
        catch (AppException)
        {
            throw;
        }
        catch (Exception ex) when (
            ex is HttpRequestException or TaskCanceledException
                or JsonException)
        {
            log.LogWarning(
                "Falha ao falar com o Mercado Pago em {Method} {Path}: {Error}",
                request.Method, request.RequestUri?.AbsolutePath,
                ex.GetType().Name);
            throw Unavailable();
        }
    }

    private static MercadoPagoPaymentDto ParsePayment(JsonElement root)
    {
        var payerEmail = root.TryGetProperty("payer", out var payer)
            && payer.ValueKind == JsonValueKind.Object
            ? Text(payer, "email")
            : "";
        DateTimeOffset? approvedAt =
            DateTimeOffset.TryParse(
                Text(root, "date_approved"), CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var parsed)
                ? parsed
                : null;
        return new MercadoPagoPaymentDto(
            Text(root, "id"),
            Text(root, "external_reference"),
            Text(root, "status").ToLowerInvariant(),
            Text(root, "status_detail"),
            Decimal(root, "transaction_amount"),
            Text(root, "currency_id").ToUpperInvariant(),
            payerEmail.Trim().ToLowerInvariant(),
            approvedAt);
    }

    private static string Text(JsonElement root, string property)
    {
        if (!root.TryGetProperty(property, out var value))
            return "";
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? "",
            JsonValueKind.Number => value.GetRawText(),
            _ => "",
        };
    }

    private static decimal Decimal(JsonElement root, string property)
    {
        if (!root.TryGetProperty(property, out var value))
            return 0;
        if (value.ValueKind == JsonValueKind.Number
            && value.TryGetDecimal(out var number))
            return number;
        return value.ValueKind == JsonValueKind.String
            && decimal.TryParse(
                value.GetString(), NumberStyles.Number,
                CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : 0;
    }

    private static AppException Unavailable() => new(
        "Não foi possível falar com o Mercado Pago agora. " +
        "Tente de novo em alguns instantes.",
        "payment_gateway_unavailable", 502);
}
