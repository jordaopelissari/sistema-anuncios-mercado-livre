using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MpIa.Domain;

namespace MpIa.Service;

/// <summary>
/// Collects visits, buyer questions and catalog competition through the
/// integration (local/mock or real API — same code path) and refreshes
/// the price diagnosis of every published ad:
///
/// - Catalog ad (new product on a sheet): buy-box dispute diagnosis
///   from price_to_win — status, winning price, missing boosts.
/// - Used/standalone ad: own-ad diagnosis — days published, visits,
///   questions and sales. Many visits + questions + zero sales after
///   15 days reads as "provável preço alto", with the reason written.
///
/// There is no competitor median: the real API does not deliver it.
/// </summary>
public sealed class MercadoLivreSyncService(
    ICompanyRepository companies,
    IMercadoLivreRepository ml,
    IMercadoLivreIntegrationService integration,
    IMlConnectionRepository connections,
    IConfiguration config,
    ILogger<MercadoLivreSyncService> log)
    : IMercadoLivreSyncService
{
    private static readonly CultureInfo PtBr = new("pt-BR");

    private static string Money(decimal value) =>
        "R$ " + value.ToString("N2", PtBr);

    public async Task SyncAllCompaniesAsync(CancellationToken ct = default)
    {
        if (integration.IsLocal)
        {
            await ml.SeedLocalDemoAsync(ct);
            foreach (var company in await companies.ListAsync(ct))
                await SyncCompanyIsolatedAsync(company.Id, ct);
            return;
        }
        // Real mode: only connected stores, staggered across the
        // interval so every store does not hit the shared Client ID
        // quota at the same second. One store failing (dead token,
        // 429) never stops the others.
        var connected = await connections.ListConnectedAsync(ct);
        var intervalMinutes = Math.Max(1,
            config.GetValue("MercadoLivre:SyncIntervalMinutes", 10));
        var stagger = connected.Count > 1
            ? TimeSpan.FromMinutes((double)intervalMinutes / connected.Count)
            : TimeSpan.Zero;
        foreach (var connection in connected)
        {
            await SyncCompanyIsolatedAsync(connection.CompanyId, ct);
            if (stagger > TimeSpan.Zero
                && connection != connected[^1])
                await Task.Delay(stagger, ct);
        }
    }

    private async Task SyncCompanyIsolatedAsync(
        string companyId, CancellationToken ct)
    {
        try
        {
            await SyncCompanyAsync(companyId, ct);
            if (!integration.IsLocal)
                await connections.TouchSyncAsync(
                    companyId, DateTime.UtcNow, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex,
                "Sincronização da company {CompanyId} falhou; " +
                "as outras lojas seguem.", companyId);
            if (!integration.IsLocal)
            {
                try
                {
                    var connection = await connections
                        .GetConnectionAsync(companyId, ct);
                    if (connection is { Status: "connected" })
                        await connections.SetConnectionStatusAsync(
                            companyId, "connected", ex.Message,
                            DateTime.UtcNow, ct);
                }
                catch (Exception inner)
                    when (inner is not OperationCanceledException)
                {
                    log.LogWarning(inner,
                        "Não foi possível registrar o erro de sync de {CompanyId}.",
                        companyId);
                }
            }
        }
    }

    public async Task SyncCompanyAsync(
        string companyId, CancellationToken ct = default)
    {
        if (integration.IsLocal)
            await ml.SeedLocalDemoAsync(ct);
        var ads = await ml.ListAdsForSyncAsync(companyId, ct);
        if (!integration.IsLocal)
            // Real mode only syncs listings that exist on Mercado
            // Livre; panel-only drafts have nothing to collect.
            ads = ads.Where(a => a.MlId.Length > 0).ToList();

        foreach (var question in await integration.FetchQuestionsAsync(
                     companyId, ads, ct))
            await ml.UpsertQuestionAsync(new AdQuestion
            {
                CompanyId = companyId,
                AdId = question.AdId,
                MlQuestionId = question.MlQuestionId,
                BuyerUsername = question.BuyerUsername,
                QuestionText = question.QuestionText,
                Status = question.Status,
                CreatedAt = question.CreatedAt,
                UpdatedAt = question.UpdatedAt,
            }, ct);

        foreach (var ad in ads)
        {
          try
          {
            var (visits, sales) = await integration.GetAdMetricsAsync(ad, ct);
            await ml.SetAdMetricsAsync(ad.Id, visits, sales, ct);
            var current = ad with { Visits = visits, SalesCount = sales };
            var diagnostic = ad.CatalogListing
                ? await CatalogDiagnosticAsync(companyId, current, ct)
                : await ReviewDiagnosticAsync(companyId, current, ct);
            await ml.ReplacePriceDiagnosticAsync(diagnostic, ct);
          }
          catch (Exception ex) when (ex is not OperationCanceledException)
          {
            // One broken listing (deleted on ML, 403) does not stop
            // the rest of the store's sync.
            log.LogWarning(ex,
                "Sync do anúncio {AdId} ({MlId}) falhou; seguindo.",
                ad.Id, ad.MlId);
          }
        }
    }

    private async Task<PriceDiagnostic> CatalogDiagnosticAsync(
        string companyId, SyncAdRow ad, CancellationToken ct)
    {
        var competition = await integration.GetCompetitionAsync(ad, ct);
        await ml.CreateCompetitionReadingAsync(new CompetitionReading
        {
            CompanyId = companyId,
            AdId = ad.Id,
            CatalogProductId = competition.CatalogProductId,
            Status = competition.Status,
            PriceToWin = competition.PriceToWin,
            CurrentPrice = competition.CurrentPrice,
            VisitShare = competition.VisitShare,
            CompetitorsSharingFirstPlace =
                competition.CompetitorsSharingFirstPlace,
            Boosts = string.Join(",", competition.Boosts),
            WinnerSeller = competition.WinnerSeller,
            WinnerPrice = competition.WinnerPrice,
            ReadAt = competition.ReadAt,
        }, ct);

        var (severity, reason, suggested) = competition.Status switch
        {
            "winning" => ("ok",
                $"Ganhando o destaque da página a {Money(ad.Price)} " +
                $"({competition.VisitShare:P0} das visitas). Não mexa no preço.",
                (decimal?)null),
            "sharing_first_place" => ("attention",
                $"Dividindo o primeiro lugar com " +
                $"{competition.CompetitorsSharingFirstPlace} vendedor(es) a " +
                $"{Money(ad.Price)}. Uma redução pequena pode desempatar.",
                competition.PriceToWin),
            "listed" => ("attention",
                "Listado na página, mas fora da disputa do destaque" +
                (competition.Boosts.Count > 0
                    ? $": falta {string.Join(", ", competition.Boosts)}."
                    : "."),
                competition.PriceToWin),
            _ => ("high",
                $"Perdendo a buy box: seu preço é {Money(ad.Price)} e o " +
                $"preço pra ganhar é {Money(competition.PriceToWin ?? ad.Price)}" +
                (competition.WinnerSeller.Length > 0
                    ? $" (destaque hoje: {competition.WinnerSeller})."
                    : "."),
                competition.PriceToWin),
        };
        return new PriceDiagnostic
        {
            CompanyId = companyId,
            AdId = ad.Id,
            Kind = "catalog",
            Severity = severity,
            Reason = reason,
            SuggestedPrice = suggested,
            CreatedAt = DateTime.UtcNow,
        };
    }

    private async Task<PriceDiagnostic> ReviewDiagnosticAsync(
        string companyId, SyncAdRow ad, CancellationToken ct)
    {
        var days = Math.Max(0,
            (DateTime.UtcNow - (ad.PublishedAt ?? ad.CreatedAt)).Days);
        var questions = await ml.CountQuestionsByAdAsync(ad.Id, ct);
        var suggestion = await integration.GetPriceSuggestionAsync(ad, ct);
        var facts = $"{days} dias publicado, {ad.Visits} visitas, " +
                    $"{questions} pergunta(s), {ad.SalesCount} venda(s)";

        string severity;
        string reason;
        decimal? suggested = null;
        if (ad.SalesCount == 0 && days > 15 && ad.Visits >= 200)
        {
            severity = "high";
            suggested = suggestion ?? Math.Round(ad.Price * 0.9m, 2);
            reason = $"{facts} — muita gente viu, ninguém comprou: " +
                     $"provável preço alto. Referência: {Money(suggested.Value)}.";
        }
        else if (ad.SalesCount == 0 && days > 15 && questions >= 2)
        {
            severity = "attention";
            suggested = suggestion;
            reason = $"{facts} — há interesse, mas a venda não sai: " +
                     "revise preço, frete e as respostas às perguntas.";
        }
        else if (ad.SalesCount == 0 && days > 15 && ad.Visits < 30)
        {
            severity = "attention";
            reason = $"{facts} — poucas visitas: o problema tende a ser " +
                     "título, foto ou palavra-chave, não o preço.";
        }
        else if (suggestion is not null && ad.Price > suggestion.Value * 1.15m)
        {
            severity = "attention";
            suggested = suggestion;
            reason = $"{facts} — preço acima da sugestão do Mercado " +
                     $"Livre ({Money(suggestion.Value)}).";
        }
        else
        {
            severity = "ok";
            reason = $"{facts} — sem sinal de preço alto por enquanto.";
        }
        return new PriceDiagnostic
        {
            CompanyId = companyId,
            AdId = ad.Id,
            Kind = "review",
            Severity = severity,
            Reason = reason,
            SuggestedPrice = suggested,
            CreatedAt = DateTime.UtcNow,
        };
    }
}

/// <summary>Buyer questions: inbox, history, answer (human-approved)
/// and the AI suggestion that never sends by itself.</summary>
public sealed class QuestionService(
    IMercadoLivreRepository ml,
    IMercadoLivreIntegrationService integration) : IQuestionService
{
    private static QuestionDto ToDto(QuestionRow row) => new(
        row.Id, row.AdId, row.AdTitle, row.PhotoKey, row.BuyerUsername,
        row.QuestionText, row.Status, row.CreatedAt, row.AnswerText,
        row.AnsweredBy, row.AnswerSource, row.AnsweredAt);

    public async Task<QuestionsResponseDto> ListAsync(
        string companyId, string status, int offset, int limit,
        CancellationToken ct = default)
    {
        // The screen's "all" tab means no status filter in SQL.
        var (rows, total, pending) = await ml.ListQuestionsAsync(
            companyId, status == "all" ? "" : status, offset, limit, ct);
        return new QuestionsResponseDto(
            rows.Select(ToDto).ToList(), total, pending);
    }

    public async Task<IReadOnlyList<QuestionDto>> HistoryAsync(
        string companyId, int adId, string buyerUsername,
        CancellationToken ct = default)
    {
        var rows = await ml.ListQuestionHistoryAsync(
            companyId, adId, buyerUsername, ct);
        return rows.Select(ToDto).ToList();
    }

    public async Task<QuestionDto> AnswerAsync(
        int questionId, string username, AnswerQuestionDto dto,
        CancellationToken ct = default)
    {
        var text = (dto.AnswerText ?? "").Trim();
        if (text.Length == 0)
            throw new AppException("Escreva a resposta antes de enviar.");
        var question = await ml.GetQuestionAsync(questionId, ct)
            ?? throw new AppException("Pergunta não encontrada.");
        if (dto.CompanyId.Length > 0 && dto.CompanyId != question.CompanyId)
            throw new AppException("Pergunta de outra loja.");
        // The answer is public and cannot be edited after sending: it
        // only leaves because a human read and approved this exact text.
        await integration.AnswerQuestionAsync(
            question.CompanyId, question.MlQuestionId, text, ct);
        await ml.CreateAnswerAsync(new AdQuestionAnswer
        {
            QuestionId = questionId,
            AnswerText = text,
            AnsweredBy = username,
            Source = dto.Source == "ai_suggestion" ? "ai_suggestion" : "manual",
            CreatedAt = DateTime.UtcNow,
        }, ct);
        var updated = await ml.GetQuestionAsync(questionId, ct)
            ?? throw new AppException("Pergunta não encontrada.");
        return ToDto(updated);
    }

    public async Task<AnswerSuggestionDto> SuggestAnswerAsync(
        int questionId, CancellationToken ct = default)
    {
        var question = await ml.GetQuestionAsync(questionId, ct)
            ?? throw new AppException("Pergunta não encontrada.");
        var text = question.QuestionText.ToLowerInvariant();

        // Negotiation, warranty and used-part condition are human-only:
        // the suggestion says so instead of inventing a commitment.
        if (ContainsAny(text, "desconto", "negoci", "menor preço", "abaixa"))
            return new AnswerSuggestionDto("", 0.2, "negociacao", true,
                "Negociação de preço é decisão humana — a IA não sugere valor.");
        if (ContainsAny(text, "garantia", "estado", "recondicionad", "defeito"))
            return new AnswerSuggestionDto("", 0.3, "condicao_garantia", true,
                "Garantia e estado da peça precisam da confirmação de quem conhece o estoque.");
        if (ContainsAny(text, "serve", "aplicação", "compatível", "ano"))
            return new AnswerSuggestionDto(
                $"Olá! Sobre \"{question.AdTitle}\": confira ano e versão do " +
                "seu veículo na descrição do anúncio — se o seu modelo estiver " +
                "listado, serve sim. Se quiser, me passe ano e versão que eu confirmo.",
                0.72, "aplicacao", false,
                "Sugestão gerada a partir do anúncio. Leia e ajuste antes de enviar.");
        if (ContainsAny(text, "frete", "entrega", "prazo", "envio"))
            return new AnswerSuggestionDto(
                "Olá! O prazo e o valor do frete aparecem na página do anúncio " +
                "informando seu CEP — postamos em até 1 dia útil após a compra.",
                0.8, "frete", false,
                "Sugestão gerada a partir do anúncio. Leia e ajuste antes de enviar.");
        if (ContainsAny(text, "original", "marca", "fabricante"))
            return new AnswerSuggestionDto(
                $"Olá! O anúncio \"{question.AdTitle}\" traz marca e especificações " +
                "na descrição. Se precisar do código da peça, me avise que confirmo no estoque.",
                0.68, "originalidade", false,
                "Sugestão gerada a partir do anúncio. Leia e ajuste antes de enviar.");
        return new AnswerSuggestionDto(
            "Olá! Obrigado pela pergunta. Vou confirmar essa informação no " +
            "estoque e já te respondo por aqui.",
            0.45, "geral", false,
            "Sugestão genérica de baixa confiança — prefira escrever a resposta.");
    }

    private static bool ContainsAny(string text, params string[] needles) =>
        needles.Any(text.Contains);
}

/// <summary>Per-user UI preferences persisted in the backend.</summary>
public sealed class UserPreferenceService(IMercadoLivreRepository ml)
    : IUserPreferenceService
{
    public Task<string> GetAsync(
        string companyId, string username, string key,
        CancellationToken ct = default) =>
        ml.GetUserPreferenceAsync(companyId, username, key, ct);

    public Task SetAsync(
        string companyId, string username, string key, string value,
        CancellationToken ct = default) =>
        ml.SetUserPreferenceAsync(new UserPreference
        {
            CompanyId = companyId,
            Username = username,
            PreferenceKey = key,
            PreferenceValue = value,
            UpdatedAt = DateTime.UtcNow,
        }, ct);
}
