using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using FarolMl.Service.ServiceExtensions;
using Microsoft.Extensions.Logging;
using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.ExternalServices.MercadoLivre;

public sealed class MercadoLivreConnectionService(
    IMlConnectionRepository connections,
    IMercadoLivreRepository mlData,
    IMercadoLivreIntegrationService integration,
    IMercadoLivreSyncService sync,
    IPostSaleService postSale,
    IMercadoLivreTokenService tokens,
    IMercadoLivreTokenCrypto crypto,
    IHttpClientFactory httpFactory,
    IMercadoLivreLinkGateService linkGate,
    IConfiguration config,
    ILogger<MercadoLivreConnectionService> log)
    : IMercadoLivreConnectionService
{
    private static readonly Meter WebhookMeter = new("FarolMl.MercadoLivre");

    private static readonly Counter<long> WebhookDiscardedCounter =
        WebhookMeter.CreateCounter<long>("mercadolivre_webhook_discarded");

    private void DiscardWebhook(string reason)
    {
        WebhookDiscardedCounter.Add(1,
            new TagList { { "reason", reason } });
        log.LogWarning(
            "Webhook do Mercado Livre descartado. Motivo: {Reason}.",
            reason);
    }

    private bool IsLocal =>
        config.GetValue("MercadoLivre:UseLocalIntegration", true);

    private int WebhookMaxAttempts => Math.Clamp(
        config.GetValue("MercadoLivre:WebhookMaxAttempts", 5), 1, 10);

    public async Task<MlConnectionStatusDto> GetStatusAsync(
        Guid companyId, CancellationToken ct = default)
    {
        var connection = await connections.GetConnectionAsync(companyId, ct);
        var latest = await connections.GetLatestImportJobAsync(
            companyId, "import", ct);
        var latestSync = await connections.GetLatestImportJobAsync(
            companyId, "sync", ct);
        var gate = await linkGate.GetGateAsync(companyId, ct);
        return new MlConnectionStatusDto(
            IsLocal,
            connection is { Status: "connected" },
            connection?.Status ?? "disconnected",
            connection?.Nickname ?? "",
            connection?.MlUserId ?? 0,
            connection?.ConnectedBy ?? "",
            connection?.ConnectedAt,
            connection?.LastSyncAt,
            connection?.LastError ?? "",
            latest is null ? null : ToDto(latest),
            latestSync is null ? null : ToDto(latestSync),
            gate.Passed,
            gate.SyncRequired);
    }

    private static MlImportStatusDto ToDto(MlImportJobDto job) => new(
        job.Id, job.Kind, job.Status, job.TotalItems, job.ImportedItems,
        job.Message, job.StartedAt, job.FinishedAt);

    public string BuildAuthorizationUrl(
        Guid companyId, string username, string nonce)
    {
        if (IsLocal)
            throw new AppException(
                "Integração local ativa (MercadoLivre:UseLocalIntegration=true): " +
                "desligue para conectar uma loja real.");
        tokens.EnsureConfigured();
        var state = crypto.SignState(companyId, username, nonce);
        return tokens.AuthBaseUrl + "/authorization" +
            "?response_type=code" +
            "&client_id=" + Uri.EscapeDataString(tokens.ClientId) +
            "&redirect_uri=" + Uri.EscapeDataString(tokens.RedirectUri) +
            "&state=" + Uri.EscapeDataString(state);
    }

    public async Task<Guid> HandleCallbackAsync(
        string code, string state, string expectedNonce,
        CancellationToken ct = default)
    {
        if (IsLocal)
            throw new AppException("Integração local ativa.");
        var (companyId, username, nonce) = crypto.VerifyState(state);
        if (expectedNonce.Length == 0
            || !System.Security.Cryptography.CryptographicOperations
                .FixedTimeEquals(
                    System.Text.Encoding.UTF8.GetBytes(nonce),
                    System.Text.Encoding.UTF8.GetBytes(expectedNonce)))
            throw new AppException(
                "Link de conexão não confere com esta sessão: comece " +
                "de novo pela tela de conexão do Mercado Livre.");
        var token = await tokens.RequestTokenAsync(
            new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["client_id"] = tokens.ClientId,
                ["client_secret"] = tokens.ClientSecret,
                ["code"] = code,
                ["redirect_uri"] = tokens.RedirectUri,
            }, ct);
        if (token.AccessToken.Length == 0 || token.RefreshToken.Length == 0)
            throw new AppException(
                "Mercado Livre não devolveu os tokens da loja.");

        using var http = httpFactory.CreateClient("mercadolivre");
        using var request = new HttpRequestMessage(
            HttpMethod.Get, tokens.ApiBaseUrl + "/users/me");
        request.Headers.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue(
                "Bearer", token.AccessToken);
        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new AppException(
                $"Mercado Livre recusou a leitura da loja ({(int)response.StatusCode}).");
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        var mlUserId = root.TryGetProperty("id", out var id)
            ? id.GetInt64() : token.UserId;
        var nickname = root.TryGetProperty("nickname", out var nick)
            ? nick.GetString() ?? "" : "";
        var existing = await connections.GetConnectionByMlUserAsync(
            mlUserId, ct);
        if (existing is not null && existing.CompanyId != companyId)
            throw new AppException(
                "Esta conta do Mercado Livre já está conectada a outra " +
                "loja do FarolML.");
        await connections.UpsertConnectionAsync(new MlConnectionDto
        {
            CompanyId = companyId,
            MlUserId = mlUserId,
            Nickname = nickname,
            Scopes = token.Scope,
            Status = "connected",
            RefreshTokenEncrypted = crypto.Encrypt(token.RefreshToken),
            ConnectedBy = username,
            ConnectedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        }, ct);
        tokens.Invalidate(companyId);
        await linkGate.InvalidateAsync(companyId, ct);
        log.LogInformation(
            "Mercado Livre conectado: company {CompanyId}, vendedor {Nickname}.",
            companyId, nickname);

        await StartImportAsync(companyId, ct);
        return companyId;
    }

    public async Task DisconnectAsync(
        Guid companyId, CancellationToken ct = default)
    {
        await connections.DeleteConnectionAsync(companyId, ct);
        tokens.Invalidate(companyId);
        await linkGate.InvalidateAsync(companyId, ct);
    }

    public async Task<bool> IsConnectedAsync(
        Guid companyId, CancellationToken ct = default)
    {
        if (IsLocal) return false;
        var connection = await connections.GetConnectionAsync(companyId, ct);
        return connection is { Status: "connected" };
    }

    public Task<MlImportStatusDto> StartImportAsync(
        Guid companyId, CancellationToken ct = default) =>
        StartJobAsync(companyId, "import", ct);

    public Task<MlImportStatusDto> StartSyncAsync(
        Guid companyId, CancellationToken ct = default) =>
        StartJobAsync(companyId, "sync", ct);

    private async Task<MlImportStatusDto> StartJobAsync(
        Guid companyId, string kind, CancellationToken ct)
    {
        if (IsLocal)
            throw new AppException(
                "Integração local ativa: não há anúncios reais para " +
                (kind == "sync" ? "sincronizar." : "importar."));
        var connection = await connections.GetConnectionAsync(companyId, ct)
            ?? throw new AppException(
                "Loja não conectada ao Mercado Livre.");
        if (connection.Status != "connected")
            throw new AppException(
                "Conexão com o Mercado Livre expirada: reconecte a loja.");
        var latest = await connections.GetLatestImportJobAsync(
            companyId, kind, ct);
        var otherKind = kind == "sync" ? "import" : "sync";
        var other = await connections.GetLatestImportJobAsync(
            companyId, otherKind, ct);
        if (IsActive(latest))
            return ToDto(latest!);
        if (IsActive(other))
            throw new AppException(
                "Já existe uma importação ou sincronização em andamento " +
                "para esta loja. Aguarde terminar.");
        if (kind == "sync")
            EnsureSyncCooldown(latest);
        var jobId = await connections.CreateImportJobAsync(
            companyId, kind, DateTime.UtcNow, ct);
        await linkGate.InvalidateAsync(companyId, ct);
        var job = await connections.GetLatestImportJobAsync(
            companyId, kind, ct);
        if (job is not null && job.Id != jobId && IsActive(job))
            return ToDto(job);
        if (job is null || job.Id != jobId)
            throw new AppException(
                "Já existe uma importação ou sincronização em andamento " +
                "para esta loja. Aguarde terminar.");
        return ToDto(job);
    }

    private static bool IsActive(MlImportJobDto? job) =>
        job is { Status: "queued" or "running" }
        && DateTime.UtcNow - job.StartedAt < TimeSpan.FromHours(2);

    private void EnsureSyncCooldown(MlImportJobDto? latest)
    {
        var cooldownMinutes = Math.Clamp(
            config.GetValue("MercadoLivre:ManualSyncCooldownMinutes", 5),
            0, 60);
        if (cooldownMinutes == 0 || latest?.FinishedAt is null)
            return;
        var elapsed = DateTime.UtcNow - latest.FinishedAt.Value;
        var cooldown = TimeSpan.FromMinutes(cooldownMinutes);
        if (elapsed >= cooldown)
            return;
        var waitMinutes = Math.Max(1,
            (int)Math.Ceiling((cooldown - elapsed).TotalMinutes));
        throw new AppException(
            "Sincronização feita há pouco. Aguarde " +
            $"{waitMinutes} minuto(s) para sincronizar de novo.");
    }

    public Task RunImportAsync(
        Guid companyId, Guid jobId, CancellationToken ct = default) =>
        RunJobAsync(companyId, jobId, "import", ct);

    private async Task RunJobAsync(
        Guid companyId, Guid jobId, string kind,
        CancellationToken ct = default)
    {
        using var partScope = LogPart.Scope(log, LogPart.Sync);
        log.LogInformation(
            "Sync: job {Kind} {JobId} empresa {CompanyId} iniciado.",
            kind, jobId, companyId);
        var job = new MlImportJobDto
        {
            Id = jobId, CompanyId = companyId, Kind = kind,
            Status = "running", StartedAt = DateTime.UtcNow,
        };
        try
        {
            var importError = "";
            try
            {
                var connection = await connections.GetConnectionAsync(
                    companyId, ct);
                var ids = await integration.ListSellerItemIdsAsync(
                    companyId, ct);
                job.TotalItems = ids.Count;
                await connections.UpdateImportJobAsync(job, ct);
                foreach (var batch in ids.Chunk(20))
                {
                    var items = await integration.GetItemsAsync(
                        companyId, batch, ct);
                    foreach (var item in items)
                    {
                        if (!BelongsToSeller(
                                item, connection?.MlUserId ?? 0))
                        {
                            DiscardWebhook("seller_mismatch");
                            continue;
                        }
                        await connections.UpsertImportedAdAsync(
                            companyId, item, DateTime.UtcNow, ct);
                        job.ImportedItems++;
                    }
                    await connections.UpdateImportJobAsync(job, ct);
                }
            }
            catch (Exception ex)
                when (kind == "sync"
                      && ex is not OperationCanceledException)
            {
                importError = ex.Message;
                log.LogWarning(ex,
                    "Sync: leitura de anúncios da empresa {CompanyId} " +
                    "falhou; perguntas e métricas seguem mesmo assim.",
                    companyId);
            }
            if (kind == "sync")
                await sync.SyncCompanyAsync(companyId, ct);
            if (importError.Length > 0)
                throw new AppException(
                    "Perguntas sincronizadas, mas a leitura de " +
                    "anúncios falhou: " + importError);
            job.Status = "done";
            job.Message = kind == "sync"
                ? $"{job.ImportedItems} anúncio(s) sincronizado(s) " +
                  "com o Mercado Livre."
                : $"{job.ImportedItems} anúncio(s) importado(s) " +
                  "do Mercado Livre.";
            job.FinishedAt = DateTime.UtcNow;
            await connections.UpdateImportJobAsync(job, ct);
            await connections.TouchSyncAsync(companyId, DateTime.UtcNow, ct);
            await linkGate.InvalidateAsync(companyId, ct);
            log.LogInformation(
                "Sync: job {Kind} {JobId} concluído, " +
                "{Imported}/{Total} anúncio(s).",
                kind, jobId, job.ImportedItems, job.TotalItems);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            job.Status = "error";
            job.Message = ex.Message;
            job.FinishedAt = DateTime.UtcNow;
            await connections.UpdateImportJobAsync(job, CancellationToken.None);
            await linkGate.InvalidateAsync(
                companyId, CancellationToken.None);
            throw;
        }
    }

    public async Task RunNextImportAsync(CancellationToken ct = default)
    {
        if (IsLocal) return;
        var job = await connections.ClaimNextImportJobAsync(
            DateTime.UtcNow, ct);
        if (job is null) return;
        try
        {
            await RunJobAsync(job.CompanyId, job.Id, job.Kind, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex,
                "Importação/sincronização do Mercado Livre falhou " +
                "(company {CompanyId}).",
                job.CompanyId);
        }
    }

    public async Task RefreshTokensAsync(CancellationToken ct = default)
    {
        using var partScope = LogPart.Scope(log, LogPart.Auth);
        if (IsLocal) return;
        foreach (var connection in await connections.ListConnectedAsync(ct))
        {
            try
            {
                await tokens.GetSellerTokenAsync(connection.CompanyId, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning(ex,
                    "Renovação de token falhou (company {CompanyId}).",
                    connection.CompanyId);
            }
        }
    }

    private static readonly HashSet<string> AllowedWebhookTopics =
    [
        "items", "catalog_item_competition", "item_competition",
        "prices", "items_prices", "questions", "orders", "orders_v2",
        "messages", "messages.created", "messages.read",
    ];

    private static bool IsAllowedWebhookResource(string resource)
    {
        if (resource.Length is 0 or > 200 || resource.Contains(".."))
            return false;
        var parts = resource.Trim('/').Split('/');
        return parts.Length >= 2
            && parts[0] is "items" or "questions" or "orders" or "catalog"
                or "messages"
            && parts.All(part => part.Length > 0
                && part.All(c => char.IsAsciiLetterOrDigit(c)
                    || c is '-' or '_'));
    }

    public async Task ReceiveWebhookAsync(
        string payload, CancellationToken ct = default)
    {
        string eventId;
        string topic;
        string resource;
        long mlUserId;
        try
        {
            using var json = JsonDocument.Parse(payload);
            var root = json.RootElement;
            eventId = root.TryGetProperty("_id", out var id)
                ? id.ToString() : "";
            topic = root.TryGetProperty("topic", out var topicElement)
                ? topicElement.GetString() ?? "" : "";
            resource = root.TryGetProperty("resource", out var resourceElement)
                ? resourceElement.GetString() ?? "" : "";
            if (!root.TryGetProperty("user_id", out var user)
                || user.ValueKind != JsonValueKind.Number)
            {
                DiscardWebhook("missing_user_id");
                return;
            }
            mlUserId = user.GetInt64();
            var applicationId = root.TryGetProperty(
                    "application_id", out var application)
                && application.ValueKind == JsonValueKind.Number
                    ? application.GetInt64().ToString()
                    : "";
            if (tokens.ClientId.Length > 0
                && applicationId != tokens.ClientId)
            {
                DiscardWebhook("application_mismatch");
                return;
            }
        }
        catch (JsonException)
        {
            DiscardWebhook("invalid_payload");
            return;
        }
        if (!AllowedWebhookTopics.Contains(topic))
        {
            DiscardWebhook("topic_not_allowed");
            return;
        }
        if (!IsAllowedWebhookResource(resource))
        {
            DiscardWebhook("resource_not_allowed");
            return;
        }
        var connection = await connections.GetConnectionByMlUserAsync(
            mlUserId, ct);
        if (connection is null)
        {
            DiscardWebhook("store_not_connected");
            return;
        }
        if (eventId.Length == 0)
            eventId = Convert.ToHexString(
                System.Security.Cryptography.SHA256.HashData(
                    System.Text.Encoding.UTF8.GetBytes(payload)));
        var inserted = await connections.InsertWebhookEventAsync(
            new MlWebhookEventDto
            {
                EventId = eventId,
                Topic = topic,
                Resource = resource,
                MlUserId = mlUserId,
                Payload = payload,
                ReceivedAt = DateTime.UtcNow,
                NextAttemptAt = DateTime.UtcNow,
            }, ct);
        if (!inserted)
            DiscardWebhook("duplicate");
    }

    public async Task ProcessWebhookEventsAsync(
        CancellationToken ct = default)
    {
        using var partScope = LogPart.Scope(log, LogPart.Webhook);
        var events = await connections.ClaimWebhookEventsAsync(
            50, DateTime.UtcNow, ct);
        if (events.Count > 0)
            log.LogInformation(
                "Webhook: {Count} evento(s) reivindicado(s).",
                events.Count);
        foreach (var webhookEvent in events)
        {

            try
            {
                var companyId = await ProcessOneAsync(webhookEvent, ct);
                await connections.CompleteWebhookEventAsync(
                    webhookEvent.Id, companyId, DateTime.UtcNow, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                var attempts = webhookEvent.Attempts + 1;
                var dead = attempts >= WebhookMaxAttempts;
                var backoff = TimeSpan.FromMinutes(
                    Math.Min(60, Math.Pow(2, attempts)));
                await connections.FailWebhookEventAsync(
                    webhookEvent.Id, ex.Message,
                    DateTime.UtcNow + backoff, dead, ct);
                log.LogWarning(ex,
                    "Webhook {EventId} falhou (tentativa {Attempts}{Dead}).",
                    webhookEvent.EventId, attempts,
                    dead ? ", dead-letter" : "");
            }
        }
    }

    private async Task<Guid?> ProcessOneAsync(
        MlWebhookEventDto webhookEvent, CancellationToken ct)
    {
        if (webhookEvent.MlUserId is null)
            throw new AppException("Webhook sem user_id: não dá para rotear.");
        var connection = await connections.GetConnectionByMlUserAsync(
            webhookEvent.MlUserId.Value, ct);
        if (connection is null)
        {

            DiscardWebhook("store_not_connected");
            return null;
        }
        var companyId = connection.CompanyId;
        var resource = webhookEvent.Resource.Trim('/');
        var lastSegment = resource.Split('/').LastOrDefault() ?? "";
        switch (webhookEvent.Topic)
        {
            case "items":
            case "catalog_item_competition":
            case "item_competition":
            case "prices":
            case "items_prices":

                if (lastSegment.StartsWith("MLB", StringComparison.Ordinal))
                {
                    var item = await integration.GetItemAsync(
                        companyId, lastSegment, ct);
                    if (item is not null
                        && BelongsToSeller(item, connection.MlUserId))
                        await connections.UpsertImportedAdAsync(
                            companyId, item, DateTime.UtcNow, ct);
                    else if (item is not null)
                        DiscardWebhook("seller_mismatch");
                }
                break;
            case "questions":
                if (lastSegment.Length > 0)
                    await SyncQuestionAsync(
                        companyId, connection.MlUserId, lastSegment, ct);
                break;
            case "messages":
            case "messages.created":
            case "messages.read":
                await postSale.SyncUnreadAsync(
                    companyId, connection.MlUserId, ct);
                break;
            case "orders":
            case "orders_v2":

                await connections.TouchSyncAsync(
                    companyId, DateTime.UtcNow, ct);
                break;
            default:

                DiscardWebhook("topic_not_allowed");
                break;
        }
        return companyId;
    }

    private static bool BelongsToSeller(
        MlItemSnapshot item, long mlUserId) =>
        mlUserId != 0 && item.SellerId == mlUserId;

    private async Task SyncQuestionAsync(
        Guid companyId, long mlUserId, string mlQuestionId,
        CancellationToken ct)
    {
        var question = await integration.GetQuestionAsync(
            companyId, mlQuestionId, ct);
        if (question is null) return;
        var adId = await connections.GetAdIdByMlIdAsync(
            companyId, question.MlItemId, ct);
        if (adId == Guid.Empty)
        {

            var item = await integration.GetItemAsync(
                companyId, question.MlItemId, ct);
            if (item is null) return;
            if (!BelongsToSeller(item, mlUserId))
            {
                DiscardWebhook("seller_mismatch");
                return;
            }
            adId = await connections.UpsertImportedAdAsync(
                companyId, item, DateTime.UtcNow, ct);
        }
        await mlData.UpsertQuestionAsync(new AdQuestionDto
        {
            CompanyId = companyId,
            AdId = adId,
            MlQuestionId = question.MlQuestionId,
            BuyerUsername = question.BuyerUsername,
            QuestionText = question.QuestionText,
            Status = question.Status,
            CreatedAt = question.CreatedAt,
            UpdatedAt = DateTime.UtcNow,
            AnswerText = question.AnswerText,
            AnsweredAt = question.AnsweredAt,
        }, ct);
    }
}
