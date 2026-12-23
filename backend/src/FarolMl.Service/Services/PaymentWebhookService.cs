using System.Text.Json;
using Microsoft.Extensions.Configuration;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;
using FarolMl.Service.ExternalServices.MercadoPago;

namespace FarolMl.Service.Services;

public sealed class PaymentWebhookService(
    IMercadoPagoGatewayService gateway,
    IPaymentReconciliationService reconciliation,
    IPaymentCheckoutRepository payments,
    IConfiguration config) : IPaymentWebhookService
{
    public async Task<PaymentWebhookResponseDto> HandleAsync(
        string payload, string queryType, string queryDataId,
        string signature, string requestId,
        CancellationToken ct = default)
    {
        var settings = MercadoPagoSettings.From(config);
        if (!settings.IsReady)
            throw new AppException(
                "A cobrança dos planos ainda não está liberada.",
                "payment_not_available", 503);
        var body = ParseBody(payload);
        var type = queryType.Trim().ToLowerInvariant();
        if (type.Length == 0) type = body.Type;
        var dataId = queryDataId.Trim();
        if (dataId.Length == 0) dataId = body.DataId;
        if (!MercadoPagoWebhookSignature.IsValid(
                settings.WebhookSecret, signature, requestId, dataId,
                DateTimeOffset.UtcNow))
            throw new AppException(
                "Assinatura do webhook inválida.",
                "invalid_webhook_signature", 401);
        if (type != "payment")
        {
            await payments.RecordWebhookEventAsync(
                requestId, dataId, body.Action, "ignored",
                DateTimeOffset.UtcNow, ct);
            return new PaymentWebhookResponseDto(true, false, "ignored");
        }
        var payment = await gateway.GetPaymentAsync(dataId, ct);
        var result = await reconciliation.ReconcileAsync(payment, ct);
        await payments.RecordWebhookEventAsync(
            requestId, payment.ProviderPaymentId, body.Action, result,
            DateTimeOffset.UtcNow, ct);
        return new PaymentWebhookResponseDto(true, true, result);
    }

    private static (string Type, string DataId, string Action)
        ParseBody(string payload)
    {
        if (payload.Trim().Length == 0)
            return ("", "", "");
        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            var type = Text(root, "type").ToLowerInvariant();
            var action = Text(root, "action");
            if (type.Length == 0 && action.Contains('.'))
                type = action.Split('.')[0].ToLowerInvariant();
            var dataId = root.TryGetProperty("data", out var data)
                && data.ValueKind == JsonValueKind.Object
                ? Text(data, "id")
                : "";
            return (type, dataId, action);
        }
        catch (JsonException)
        {
            throw new AppException(
                "Webhook com conteúdo inválido.",
                "invalid_webhook_payload", 400);
        }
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
}
