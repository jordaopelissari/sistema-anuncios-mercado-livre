using System.Globalization;
using Microsoft.Extensions.Configuration;
using FarolMl.Service.ServiceExtensions;
using Microsoft.Extensions.Logging;
using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.ExternalServices.MercadoLivre;

public sealed class MercadoLivreSyncService(
    ICompanyRepository companies,
    IMercadoLivreRepository ml,
    IMercadoLivreIntegrationService integration,
    IMlConnectionRepository connections,
    IPostSaleService postSale,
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
        Guid companyId, CancellationToken ct)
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
        Guid companyId, CancellationToken ct = default)
    {
        using var partScope = LogPart.Scope(log, LogPart.Sync);
        if (integration.IsLocal)
            await ml.SeedLocalDemoAsync(ct);
        var ads = await ml.ListAdsForSyncAsync(companyId, ct);
        if (!integration.IsLocal)

            ads = ads.Where(a => a.MlId.Length > 0).ToList();

        var questionError = "";
        try
        {
            foreach (var question in await integration.FetchQuestionsAsync(
                         companyId, ads, ct))
                await ml.UpsertQuestionAsync(new AdQuestionDto
                {
                    CompanyId = companyId,
                    AdId = question.AdId,
                    MlQuestionId = question.MlQuestionId,
                    BuyerUsername = question.BuyerUsername,
                    QuestionText = question.QuestionText,
                    Status = question.Status,
                    CreatedAt = question.CreatedAt,
                    UpdatedAt = question.UpdatedAt,
                    AnswerText = question.AnswerText,
                    AnsweredAt = question.AnsweredAt,
                }, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            questionError = ex.Message;
            log.LogWarning(ex,
                "Sync: perguntas da empresa {CompanyId} não " +
                "reconciliadas nesta rodada; anúncios seguem.",
                companyId);
        }

        try
        {
            await postSale.SyncCompanyAsync(companyId, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex,
                "Sync: pós-venda da empresa {CompanyId} não " +
                "reconciliado nesta rodada; anúncios seguem.",
                companyId);
        }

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

            log.LogWarning(ex,
                "Sync do anúncio {AdId} ({MlId}) falhou; seguindo.",
                ad.Id, ad.MlId);
          }
        }
        if (questionError.Length > 0)
            throw new AppException(
                "Anúncios sincronizados, mas as perguntas não: " +
                questionError);
    }

    private async Task<PriceDiagnosticDto> CatalogDiagnosticAsync(
        Guid companyId, SyncAdRow ad, CancellationToken ct)
    {
        var competition = await integration.GetCompetitionAsync(ad, ct);
        await ml.CreateCompetitionReadingAsync(new CompetitionReadingDto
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
        return new PriceDiagnosticDto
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

    private async Task<PriceDiagnosticDto> ReviewDiagnosticAsync(
        Guid companyId, SyncAdRow ad, CancellationToken ct)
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
        return new PriceDiagnosticDto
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
