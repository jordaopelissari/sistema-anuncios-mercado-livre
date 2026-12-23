using System.Collections.Concurrent;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using FarolMl.Domain;
using StackExchange.Redis;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.ExternalServices.MercadoLivre;

public sealed class RateLimitedMercadoLivreIntegrationService(
    IMercadoLivreIntegrationService inner,
    IMercadoLivreRateLimiter limiter) : IMercadoLivreIntegrationService
{
    public bool IsLocal => inner.IsLocal;

    public Task<CatalogSheetSearchResultDto> SearchCatalogSheetsAsync(
        Guid companyId, string query, int offset, int limit,
        CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.SearchCatalogSheetsAsync(
                companyId, query, offset, limit, token),
            ct);

    public Task<CompetitionDto> GetCompetitionAsync(
        SyncAdRow ad, CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            ad.CompanyId,
            token => inner.GetCompetitionAsync(ad, token),
            ct);

    public Task<(int Visits, int SalesCount)> GetAdMetricsAsync(
        SyncAdRow ad, CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            ad.CompanyId,
            token => inner.GetAdMetricsAsync(ad, token),
            ct);

    public Task<IReadOnlyList<QuestionRow>> FetchQuestionsAsync(
        Guid companyId, IReadOnlyList<SyncAdRow> ads,
        CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.FetchQuestionsAsync(companyId, ads, token),
            ct);

    public Task AnswerQuestionAsync(
        Guid companyId, string mlQuestionId, string answerText,
        CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.AnswerQuestionAsync(
                companyId, mlQuestionId, answerText, token),
            ct);

    public Task<decimal?> GetPriceSuggestionAsync(
        SyncAdRow ad, CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            ad.CompanyId,
            token => inner.GetPriceSuggestionAsync(ad, token),
            ct);

    public Task<PublishResult> PublishAdAsync(
        AdDto ad, CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            ad.CompanyId,
            token => inner.PublishAdAsync(ad, token),
            ct);

    public Task<(decimal Market, int Comparables)> ComparePriceAsync(
        Guid adId, decimal currentPrice, decimal? savedMarketPrice,
        CancellationToken ct = default) =>
        inner.ComparePriceAsync(adId, currentPrice, savedMarketPrice, ct);

    public Task<PublishResult> PauseAdAsync(
        Guid companyId, string mlId, CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.PauseAdAsync(companyId, mlId, token),
            ct);

    public Task<IReadOnlyList<string>> ListSellerItemIdsAsync(
        Guid companyId, CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.ListSellerItemIdsAsync(companyId, token),
            ct);

    public Task<IReadOnlyList<MlItemSnapshot>> GetItemsAsync(
        Guid companyId, IReadOnlyList<string> mlIds,
        CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.GetItemsAsync(companyId, mlIds, token),
            ct);

    public Task<MlItemSnapshot?> GetItemAsync(
        Guid companyId, string mlId, CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.GetItemAsync(companyId, mlId, token),
            ct);

    public Task<MlQuestionSnapshot?> GetQuestionAsync(
        Guid companyId, string mlQuestionId,
        CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.GetQuestionAsync(companyId, mlQuestionId, token),
            ct);

    public Task<IReadOnlyList<DispatchTodayItemDto>> GetDispatchTodayAsync(
        Guid companyId, long mlUserId,
        CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.GetDispatchTodayAsync(
                companyId, mlUserId, token),
            ct);

    public Task<IReadOnlyList<PostSaleOrderSnapshot>>
        GetRecentOrdersForPostSaleAsync(
            Guid companyId, long mlUserId,
            CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.GetRecentOrdersForPostSaleAsync(
                companyId, mlUserId, token),
            ct);

    public Task<IReadOnlyList<PostSaleUnreadSnapshot>>
        GetUnreadPostSaleAsync(
            Guid companyId, long sellerId,
            CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.GetUnreadPostSaleAsync(
                companyId, sellerId, token),
            ct);

    public Task<IReadOnlyList<PostSaleMessageSnapshot>>
        GetPostSaleMessagesAsync(
            Guid companyId, string packId, long sellerId,
            CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.GetPostSaleMessagesAsync(
                companyId, packId, sellerId, token),
            ct);

    public Task<PostSaleMessageSnapshot?> GetPostSaleMessageAsync(
        Guid companyId, string mlMessageId,
        CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.GetPostSaleMessageAsync(
                companyId, mlMessageId, token),
            ct);

    public Task<PostSaleMessageSnapshot> SendPostSaleMessageAsync(
        Guid companyId, string packId, long sellerId,
        long recipientUserId, string text,
        CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.SendPostSaleMessageAsync(
                companyId, packId, sellerId, recipientUserId, text,
                token),
            ct);

    public Task<SalesStatusFetchDto> GetSalesStatusAsync(
        Guid companyId, long mlUserId, int periodDays,
        CancellationToken ct = default) =>
        limiter.ExecuteAsync(
            companyId,
            token => inner.GetSalesStatusAsync(
                companyId, mlUserId, periodDays, token),
            ct);
}
