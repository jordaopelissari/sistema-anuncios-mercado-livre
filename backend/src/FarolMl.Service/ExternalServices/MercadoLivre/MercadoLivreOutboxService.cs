using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using FarolMl.Service.ServiceExtensions;
using Microsoft.Extensions.Logging;

namespace FarolMl.Service.ExternalServices.MercadoLivre;

public sealed class MercadoLivreOutboxService(
    IMlOutboxRepository outbox,
    IAdRepository ads,
    IMercadoLivreRepository mlData,
    IPostSaleRepository postSale,
    IMercadoLivreIntegrationService integration,
    IMlConnectionRepository connections,
    IConfiguration config,
    ILogger<MercadoLivreOutboxService> log)
    : IMercadoLivreOutboxService
{
    private int MaxAttempts => Math.Clamp(
        config.GetValue("MercadoLivre:OutboxMaxAttempts", 5), 1, 10);

    public Task EnqueuePublishAdAsync(
        AdDto ad, CancellationToken ct = default) =>
        EnqueueAsync(
            ad.CompanyId, "ad", ad.Id, "publish_ad",
            new PublishAdCommandPayload(ad), ct);

    public Task EnqueuePauseAdAsync(
        Guid companyId, Guid adId, string mlId,
        CancellationToken ct = default) =>
        EnqueueAsync(
            companyId, "ad", adId, "pause_ad",
            new PauseAdCommandPayload(adId, mlId, DateTime.UtcNow), ct);

    public Task EnqueueUpdateAdPriceAsync(
        AdDto ad, decimal price, CancellationToken ct = default) =>
        EnqueueAsync(
            ad.CompanyId, "ad", ad.Id, "update_ad_price",
            new UpdateAdPriceCommandPayload(ad, price), ct);

    public Task EnqueueAnswerQuestionAsync(
        Guid companyId, AnswerQuestionCommandPayload payload,
        CancellationToken ct = default) =>
        EnqueueAsync(
            companyId, "question", payload.QuestionId, "answer_question",
            payload, ct);

    public Task EnqueueSendPostSaleMessageAsync(
        Guid companyId, SendPostSaleMessageCommandPayload payload,
        CancellationToken ct = default) =>
        EnqueueAsync(
            companyId, "post_sale_message", payload.MessageId,
            "send_post_sale_message", payload, ct);

    public async Task ProcessCommandsAsync(CancellationToken ct = default)
    {
        var commands = await outbox.ClaimCommandsAsync(
            20, DateTime.UtcNow, ct);
        if (commands.Count > 0)
            log.LogInformation(
                "Outbox: {Count} comando(s) reivindicado(s).",
                commands.Count);
        foreach (var command in commands)
        {
            try
            {
                using (LogPart.Scope(log,
                    command.CommandType == "publish_ad"
                        ? LogPart.Publish : LogPart.Outbox))
                {
                    log.LogInformation(
                        "Outbox: executando {CommandType} {CommandId} " +
                        "empresa {CompanyId} agregado {AggregateId} " +
                        "tentativa {Attempt}.",
                        command.CommandType, command.Id,
                        command.CompanyId, command.AggregateId,
                        command.Attempts + 1);
                    await ProcessOneAsync(command, ct);
                }
                await outbox.CompleteCommandAsync(
                    command.Id, DateTime.UtcNow, ct);
                log.LogInformation(
                    "Outbox: {CommandType} {CommandId} concluído.",
                    command.CommandType, command.Id);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                var attempts = command.Attempts + 1;
                var dead = attempts >= MaxAttempts;
                var delay = TimeSpan.FromSeconds(
                    Math.Min(900, 15 * Math.Pow(2, attempts - 1)));
                await outbox.FailCommandAsync(
                    command.Id, ex.Message,
                    DateTime.UtcNow.Add(delay), dead, ct);
                await MarkFailedAsync(
                    command, ex.Message, attempts, dead, ct);
                using (LogPart.Scope(log,
                    command.CommandType == "publish_ad"
                        ? LogPart.Publish : LogPart.Outbox))
                {
                    if (dead)
                        log.LogError(ex,
                            "Outbox: {CommandType} {CommandId} morto " +
                            "após {Attempts} tentativa(s): {Error}",
                            command.CommandType, command.Id,
                            attempts, ex.Message);
                    else
                        log.LogWarning(
                            "Outbox: {CommandType} {CommandId} falhou " +
                            "na tentativa {Attempts}/{MaxAttempts}, " +
                            "próxima em {DelaySeconds}s: {Error}",
                            command.CommandType, command.Id,
                            attempts, MaxAttempts,
                            (int)delay.TotalSeconds, ex.Message);
                }
            }
        }
    }

    private async Task EnqueueAsync<T>(
        Guid companyId, string aggregateType, Guid aggregateId,
        string commandType, T payload, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(payload);
        var hash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(json)))
            .ToLowerInvariant();
        var now = DateTime.UtcNow;
        var inserted = await outbox.InsertCommandAsync(new MlOutboxCommandDto
        {
            Id = Guid.CreateVersion7(),
            CompanyId = companyId,
            AggregateType = aggregateType,
            AggregateId = aggregateId,
            CommandType = commandType,
            IdempotencyKey = $"{commandType}:{aggregateId}:{hash}",
            Payload = json,
            Status = "pending",
            CreatedAt = now,
            UpdatedAt = now,
            NextAttemptAt = now,
        }, ct);
        using (LogPart.Scope(log,
            commandType == "publish_ad"
                ? LogPart.Publish : LogPart.Outbox))
            log.LogInformation(
                "Outbox: {CommandType} enfileirado empresa " +
                "{CompanyId} agregado {AggregateId} novo={Inserted}.",
                commandType, companyId, aggregateId, inserted);
    }

    private async Task ProcessOneAsync(
        MlOutboxCommandDto command, CancellationToken ct)
    {
        await EnsureRealIntegrationAsync(command.CompanyId, ct);
        switch (command.CommandType)
        {
            case "publish_ad":
            {
                var payload = Deserialize<PublishAdCommandPayload>(command);
                var current = await ads.GetAsync(payload.Ad.Id, ct);
                if (current is null) return;
                var result = await integration.PublishAdAsync(current, ct);
                EnsureUpdated(result);
                current.MlId = result.MlId.Length > 0
                    ? result.MlId : current.MlId;
                current.Stage = "publicado";
                current.MlSyncStatus = "sincronizado";
                current.MlSyncMessage = result.Message;
                current.PublishedAt ??= DateTime.UtcNow;
                current.UpdatedAt = DateTime.UtcNow;
                await ads.UpdateAsync(current, ct);
                return;
            }
            case "pause_ad":
            {
                var payload = Deserialize<PauseAdCommandPayload>(command);
                var current = await ads.GetAsync(payload.AdId, ct);
                if (current is null) return;
                var result = await integration.PauseAdAsync(
                    command.CompanyId, payload.MlId, ct);
                EnsureUpdated(result);
                current.Stage = "pausado";
                current.MlSyncStatus = "sincronizado";
                current.MlSyncMessage = result.Message;
                current.UpdatedAt = DateTime.UtcNow;
                await ads.UpdateAsync(current, ct);
                return;
            }
            case "update_ad_price":
            {
                var payload = Deserialize<UpdateAdPriceCommandPayload>(command);
                var current = await ads.GetAsync(payload.Ad.Id, ct);
                if (current is null) return;
                payload.Ad.MlId = current.MlId.Length > 0
                    ? current.MlId : payload.Ad.MlId;
                payload.Ad.Price = payload.Price;
                var result = await integration.PublishAdAsync(payload.Ad, ct);
                EnsureUpdated(result);
                await ads.SetPriceAsync(
                    payload.Ad.Id, payload.Ad.CompanyId, payload.Price,
                    "sincronizado",
                    result.Message, DateTime.UtcNow, ct);
                return;
            }
            case "answer_question":
            {
                var payload = Deserialize<AnswerQuestionCommandPayload>(command);
                var question = await mlData.GetQuestionAsync(
                    payload.QuestionId, ct);
                if (question is null) return;
                if (question.Status != "answered")
                    await integration.AnswerQuestionAsync(
                        command.CompanyId, payload.MlQuestionId,
                        payload.AnswerText, ct);
                await mlData.CreateAnswerAsync(new AdQuestionAnswerDto
                {
                    Id = payload.AnswerId,
                    QuestionId = payload.QuestionId,
                    AnswerText = payload.AnswerText,
                    AnsweredBy = payload.AnsweredBy,
                    Source = payload.Source,
                    CreatedAt = DateTime.UtcNow,
                }, ct);
                return;
            }
            case "send_post_sale_message":
            {
                var payload =
                    Deserialize<SendPostSaleMessageCommandPayload>(
                        command);
                var message = await postSale.GetMessageAsync(
                    payload.MessageId, ct);
                if (message is null) return;
                if (message.SyncStatus == "sent"
                    && message.MlMessageId.Length > 0)
                    return;
                await postSale.SetMessageSyncAsync(
                    payload.MessageId, "sending",
                    "Enviando ao Mercado Livre…", "", null, ct);
                var sent = await integration.SendPostSaleMessageAsync(
                    command.CompanyId, payload.PackId,
                    payload.SellerId, payload.RecipientUserId,
                    payload.Text, ct);
                await postSale.SetMessageSyncAsync(
                    payload.MessageId, "sent", "",
                    sent.MlMessageId, sent.CreatedAt, ct);
                return;
            }
            default:
                throw new AppException(
                    $"Comando outbox desconhecido: {command.CommandType}.");
        }
    }

    private async Task EnsureRealIntegrationAsync(
        Guid companyId, CancellationToken ct)
    {
        if (!integration.IsLocal) return;
        var connection = await connections.GetConnectionAsync(
            companyId, ct);
        if (connection is { Status: "connected" })
            throw new AppException(
                "Integração local/mock ativa com loja conectada ao " +
                "Mercado Livre real: publicação recusada para não gerar " +
                "anúncio falso. Defina MERCADOLIVRE_USE_LOCAL=false " +
                "na API e no Worker e recrie os dois.");
    }

    private async Task MarkFailedAsync(
        MlOutboxCommandDto command, string error, int attempts,
        bool dead, CancellationToken ct)
    {
        if (command.AggregateType == "question")
        {
            await mlData.SetQuestionAnswerSyncAsync(
                command.AggregateId,
                dead ? "falhou" : "pendente",
                dead
                    ? "Não foi possível enviar a resposta ao " +
                      "Mercado Livre. " + error
                    : $"Tentativa {attempts} de envio da resposta " +
                      $"recusada: {error} Nova tentativa automática " +
                      "em instantes.",
                ct);
            return;
        }
        if (command.AggregateType == "post_sale_message")
        {
            await postSale.SetMessageSyncAsync(
                command.AggregateId,
                dead ? "failed" : "queued",
                dead
                    ? "Não foi possível enviar a mensagem ao " +
                      "Mercado Livre. " + error +
                      " Corrija e use Reenviar."
                    : $"Tentativa {attempts} de envio recusada: " +
                      $"{error} Nova tentativa automática em " +
                      "instantes.",
                "", null, ct);
            return;
        }
        if (command.AggregateType != "ad") return;
        var ad = await ads.GetAsync(command.AggregateId, ct);
        if (ad is null) return;
        ad.MlSyncStatus = dead ? "falhou" : "pendente";
        ad.MlSyncMessage = dead
            ? "Não foi possível concluir a sincronização com o " +
              "Mercado Livre. " + error
            : $"Tentativa {attempts} de publicação recusada: {error} " +
              "Nova tentativa automática em instantes.";
        if (dead && command.CommandType == "publish_ad"
            && ad.MlId.Length == 0)
            ad.Stage = "revisao";
        ad.UpdatedAt = DateTime.UtcNow;
        await ads.UpdateAsync(ad, ct);
    }

    private static T Deserialize<T>(MlOutboxCommandDto command) =>
        JsonSerializer.Deserialize<T>(command.Payload)
        ?? throw new AppException("Payload outbox inválido.");

    private static void EnsureUpdated(PublishResult result)
    {
        if (!result.Updated)
            throw new AppException(result.Message);
    }
}
