using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MpIa.Domain;

namespace MpIa.Service;

// ─────────────────────────────────────────────────────────────────────────────
// Conexão da loja + importação + webhooks (integração real).
//
// - OAuth authorization_code: o front só recebe a URL de autorização
//   (state assinado com company_id + nonce + expiração). O callback
//   troca o code, lê /users/me, grava ml_user_id/nickname/escopos e o
//   refresh token CRIPTOGRAFADO. Um ml_user_id por company (índice
//   único); token nunca vai ao front.
// - Ao conectar (e no "importar agora"), a importação roda em segundo
//   plano: scan/scroll dos ids + multiget de 20 em 20, upsert
//   idempotente por (company, ml_id), tudo pelo limitador por loja.
// - Webhook: o receiver grava deduplicado e responde 200 rápido; o
//   processamento é assíncrono, roteado por user_id → company, com
//   retry/backoff e dead-letter. Uma loja quebrada não trava as outras.
// - No modo local (UseLocalIntegration=true) nada disso chama o ML:
//   status diz "local" e conectar é recusado com mensagem clara.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>Store connection, initial import and webhook processing.</summary>
public sealed class MercadoLivreConnectionService(
    IMlConnectionRepository connections,
    IMercadoLivreRepository mlData,
    IMercadoLivreIntegrationService integration,
    MercadoLivreTokenService tokens,
    MercadoLivreTokenCrypto crypto,
    IHttpClientFactory httpFactory,
    IConfiguration config,
    IServiceScopeFactory scopes,
    ILogger<MercadoLivreConnectionService> log)
    : IMercadoLivreConnectionService
{
    private bool IsLocal =>
        config.GetValue("MercadoLivre:UseLocalIntegration", true);

    private int WebhookMaxAttempts => Math.Clamp(
        config.GetValue("MercadoLivre:WebhookMaxAttempts", 5), 1, 10);

    public async Task<MlConnectionStatusDto> GetStatusAsync(
        string companyId, CancellationToken ct = default)
    {
        var connection = await connections.GetConnectionAsync(companyId, ct);
        var latest = await connections.GetLatestImportJobAsync(companyId, ct);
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
            latest is null ? null : ToDto(latest));
    }

    private static MlImportStatusDto ToDto(MlImportJob job) => new(
        job.Id, job.Status, job.TotalItems, job.ImportedItems,
        job.Message, job.StartedAt, job.FinishedAt);

    public string BuildAuthorizationUrl(string companyId, string username)
    {
        if (IsLocal)
            throw new AppException(
                "Integração local ativa (MercadoLivre:UseLocalIntegration=true): " +
                "desligue para conectar uma loja real.");
        tokens.EnsureConfigured();
        var state = crypto.SignState(companyId, username);
        return tokens.AuthBaseUrl + "/authorization" +
            "?response_type=code" +
            "&client_id=" + Uri.EscapeDataString(tokens.ClientId) +
            "&redirect_uri=" + Uri.EscapeDataString(tokens.RedirectUri) +
            "&state=" + Uri.EscapeDataString(state);
    }

    public async Task<string> HandleCallbackAsync(
        string code, string state, CancellationToken ct = default)
    {
        if (IsLocal)
            throw new AppException("Integração local ativa.");
        var (companyId, username) = crypto.VerifyState(state);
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
        // /users/me confirma quem autorizou (nickname + id) com o
        // próprio token do vendedor recém-emitido.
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
        await connections.UpsertConnectionAsync(new MlConnection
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
        log.LogInformation(
            "Mercado Livre conectado: company {CompanyId}, vendedor {Nickname}.",
            companyId, nickname);
        // Importação inicial em segundo plano: o callback responde já,
        // a tela acompanha pelo status da importação.
        await StartImportAsync(companyId, ct);
        return companyId;
    }

    public async Task DisconnectAsync(
        string companyId, CancellationToken ct = default)
    {
        await connections.DeleteConnectionAsync(companyId, ct);
        tokens.Invalidate(companyId);
    }

    public async Task<bool> IsConnectedAsync(
        string companyId, CancellationToken ct = default)
    {
        if (IsLocal) return false;
        var connection = await connections.GetConnectionAsync(companyId, ct);
        return connection is { Status: "connected" };
    }

    public async Task<MlImportStatusDto> StartImportAsync(
        string companyId, CancellationToken ct = default)
    {
        if (IsLocal)
            throw new AppException(
                "Integração local ativa: não há anúncios reais para importar.");
        var connection = await connections.GetConnectionAsync(companyId, ct)
            ?? throw new AppException(
                "Loja não conectada ao Mercado Livre.");
        if (connection.Status != "connected")
            throw new AppException(
                "Conexão com o Mercado Livre expirada: reconecte a loja.");
        var latest = await connections.GetLatestImportJobAsync(companyId, ct);
        if (latest is { Status: "running" }
            && DateTime.UtcNow - latest.StartedAt < TimeSpan.FromHours(2))
            return ToDto(latest);
        var jobId = await connections.CreateImportJobAsync(
            companyId, DateTime.UtcNow, ct);
        // Segundo plano com escopo próprio: a requisição que disparou
        // não fica presa esperando a loja inteira importar.
        _ = Task.Run(async () =>
        {
            try
            {
                using var scope = scopes.CreateScope();
                var service = scope.ServiceProvider
                    .GetRequiredService<IMercadoLivreConnectionService>();
                await service.RunImportAsync(companyId, jobId);
            }
            catch (Exception ex)
            {
                log.LogWarning(ex,
                    "Importação do Mercado Livre falhou (company {CompanyId}).",
                    companyId);
            }
        });
        var job = await connections.GetLatestImportJobAsync(companyId, ct);
        return job is null
            ? new MlImportStatusDto(jobId, "running", 0, 0, "",
                DateTime.UtcNow, null)
            : ToDto(job);
    }

    public async Task RunImportAsync(
        string companyId, int jobId, CancellationToken ct = default)
    {
        var job = new MlImportJob
        {
            Id = jobId, CompanyId = companyId, Status = "running",
            StartedAt = DateTime.UtcNow,
        };
        try
        {
            var ids = await integration.ListSellerItemIdsAsync(companyId, ct);
            job.TotalItems = ids.Count;
            await connections.UpdateImportJobAsync(job, ct);
            foreach (var batch in ids.Chunk(20))
            {
                // Cada lote passa pelo limitador por loja (decorator).
                var items = await integration.GetItemsAsync(
                    companyId, batch, ct);
                foreach (var item in items)
                {
                    await connections.UpsertImportedAdAsync(
                        companyId, item, DateTime.UtcNow, ct);
                    job.ImportedItems++;
                }
                await connections.UpdateImportJobAsync(job, ct);
            }
            job.Status = "done";
            job.Message =
                $"{job.ImportedItems} anúncio(s) importado(s) do Mercado Livre.";
            job.FinishedAt = DateTime.UtcNow;
            await connections.UpdateImportJobAsync(job, ct);
            await connections.TouchSyncAsync(companyId, DateTime.UtcNow, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            job.Status = "error";
            job.Message = ex.Message;
            job.FinishedAt = DateTime.UtcNow;
            await connections.UpdateImportJobAsync(job, CancellationToken.None);
            throw;
        }
    }

    // ── Webhooks ──────────────────────────────────────────────────────────

    public async Task ReceiveWebhookAsync(
        string payload, CancellationToken ct = default)
    {
        // Validação de origem no que dá: o ML não assina o webhook;
        // a defesa é não confiar no conteúdo — só topic/resource/
        // user_id são lidos, e o dado de verdade é relido da API com
        // o token da loja. Payload ilegível é guardado mesmo assim
        // (com id sintético) para não perder o rastro, e morre no
        // processamento como dead-letter se não der para rotear.
        var eventId = "";
        var topic = "";
        var resource = "";
        long? mlUserId = null;
        try
        {
            using var json = JsonDocument.Parse(payload);
            var root = json.RootElement;
            eventId = root.TryGetProperty("_id", out var id)
                ? id.ToString() : "";
            topic = root.TryGetProperty("topic", out var t)
                ? t.GetString() ?? "" : "";
            resource = root.TryGetProperty("resource", out var r)
                ? r.GetString() ?? "" : "";
            if (root.TryGetProperty("user_id", out var user)
                && user.ValueKind == JsonValueKind.Number)
                mlUserId = user.GetInt64();
        }
        catch (JsonException)
        {
            log.LogWarning("Webhook do Mercado Livre com payload ilegível.");
        }
        if (eventId.Length == 0)
            eventId = "sem-id-" + Guid.NewGuid().ToString("N");
        var inserted = await connections.InsertWebhookEventAsync(
            new MlWebhookEvent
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
            log.LogInformation(
                "Webhook duplicado ignorado: {EventId}.", eventId);
    }

    public async Task ProcessWebhookEventsAsync(
        CancellationToken ct = default)
    {
        var events = await connections.ClaimWebhookEventsAsync(
            50, DateTime.UtcNow, ct);
        foreach (var webhookEvent in events)
        {
            // Isolamento por evento/company: a falha de uma loja vira
            // retry/dead-letter dela, nunca trava as outras.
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

    private async Task<string> ProcessOneAsync(
        MlWebhookEvent webhookEvent, CancellationToken ct)
    {
        if (webhookEvent.MlUserId is null)
            throw new AppException("Webhook sem user_id: não dá para rotear.");
        var connection = await connections.GetConnectionByMlUserAsync(
            webhookEvent.MlUserId.Value, ct);
        if (connection is null)
        {
            // Vendedor sem loja conectada (ex.: webhook antigo): não é
            // erro transitório — conclui sem fazer nada.
            log.LogInformation(
                "Webhook de vendedor sem loja conectada ignorado: {MlUserId}.",
                webhookEvent.MlUserId);
            return "";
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
                // Relê o anúncio da API (o webhook só avisa que mudou).
                if (lastSegment.StartsWith("MLB", StringComparison.Ordinal))
                {
                    var item = await integration.GetItemAsync(
                        companyId, lastSegment, ct);
                    if (item is not null)
                        await connections.UpsertImportedAdAsync(
                            companyId, item, DateTime.UtcNow, ct);
                }
                break;
            case "questions":
                if (lastSegment.Length > 0)
                    await SyncQuestionAsync(companyId, lastSegment, ct);
                break;
            case "orders":
            case "orders_v2":
                // Pedido novo muda vendas/estoque: a reconciliação do
                // polling (10 min) recolhe; aqui só marca a loja como
                // sincronizada para a tela refletir movimento.
                // TODO: ler o pedido e baixar estoque/vendas na hora.
                await connections.TouchSyncAsync(
                    companyId, DateTime.UtcNow, ct);
                break;
            default:
                // Tópico sem tratamento (assinatura ampla no DevCenter):
                // conclui sem erro para não encher a fila.
                log.LogInformation(
                    "Webhook de tópico sem tratamento: {Topic}.",
                    webhookEvent.Topic);
                break;
        }
        return companyId;
    }

    private async Task SyncQuestionAsync(
        string companyId, string mlQuestionId, CancellationToken ct)
    {
        var question = await integration.GetQuestionAsync(
            companyId, mlQuestionId, ct);
        if (question is null) return;
        var adId = await connections.GetAdIdByMlIdAsync(
            companyId, question.MlItemId, ct);
        if (adId == 0)
        {
            // Pergunta de anúncio ainda não importado: importa o
            // anúncio primeiro, senão a pergunta não tem onde morar.
            var item = await integration.GetItemAsync(
                companyId, question.MlItemId, ct);
            if (item is null) return;
            adId = await connections.UpsertImportedAdAsync(
                companyId, item, DateTime.UtcNow, ct);
        }
        await mlData.UpsertQuestionAsync(new AdQuestion
        {
            CompanyId = companyId,
            AdId = adId,
            MlQuestionId = question.MlQuestionId,
            BuyerUsername = question.BuyerUsername,
            QuestionText = question.QuestionText,
            Status = question.Status,
            CreatedAt = question.CreatedAt,
            UpdatedAt = DateTime.UtcNow,
        }, ct);
    }
}
