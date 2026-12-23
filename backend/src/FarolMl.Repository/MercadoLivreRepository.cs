using AutoMapper;
using Dapper;
using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

using FarolMl.Repository.Base;

using FarolMl.Repository.Entities;

namespace FarolMl.Repository;

public sealed class MercadoLivreRepository(IDbConnectionFactory factory, IMapper mapper)
    : RepositoryBase(factory, mapper), IMercadoLivreRepository
{
    public async Task<IReadOnlyList<SyncAdRow>> ListAdsForSyncAsync(
        Guid companyId, CancellationToken ct = default)
    {
        var rows = await QueryFunctionAsync<SyncAdRow>(
            "SELECT * FROM sp_ads_for_sync(@p_company)",
            new { p_company = companyId }, ct);
        return rows.ToList();
    }

    public Task SetAdMetricsAsync(
        Guid adId, int visits, int salesCount, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_ad_set_metrics(@p_id, @p_visits, @p_sales_count)",
            new { p_id = adId, p_visits = visits, p_sales_count = salesCount }, ct);

    public Task UpsertQuestionAsync(
        AdQuestionDto question, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_question_upsert(@p_company, @p_ad_id, @p_ml_question_id, @p_buyer, @p_text, @p_status, @p_created_at, @p_updated_at, @p_answer_text, @p_answered_at)",
            new
            {
                p_company = question.CompanyId,
                p_ad_id = question.AdId,
                p_ml_question_id = question.MlQuestionId,
                p_buyer = question.BuyerUsername,
                p_text = question.QuestionText,
                p_status = question.Status,
                p_created_at = question.CreatedAt,
                p_updated_at = question.UpdatedAt,
                p_answer_text = question.AnswerText,
                p_answered_at = question.AnsweredAt,
            }, ct);

    public Task SetQuestionAnswerSyncAsync(
        Guid questionId, string status, string message,
        CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_question_answer_sync_set(@p_id, @p_status, @p_message, @p_now)",
            new
            {
                p_id = questionId, p_status = status,
                p_message = message, p_now = DateTime.UtcNow,
            }, ct);

    public async Task<(IReadOnlyList<QuestionRow> Questions, long Total, long Pending)>
        ListQuestionsAsync(
            Guid companyId, string status, int offset, int limit,
            CancellationToken ct = default)
    {
        var rows = await QueryFunctionAsync<QuestionRow>(
            "SELECT * FROM sp_questions_list(@p_company, @p_status, @p_offset, @p_limit)",
            new { p_company = companyId, p_status = status, p_offset = offset, p_limit = limit }, ct);
        var counts = await QueryFunctionSingleOrDefaultAsync<QuestionCounts>(
            "SELECT * FROM sp_questions_counts(@p_company, @p_status)",
            new { p_company = companyId, p_status = status }, ct);
        return (rows.ToList(), counts?.Total ?? 0, counts?.Pending ?? 0);
    }

    private sealed record QuestionCounts(long Total, long Pending);

    public Task<QuestionRow?> GetQuestionAsync(Guid id, CancellationToken ct = default) =>
        QueryFunctionSingleOrDefaultAsync<QuestionRow>(
            "SELECT * FROM sp_question_get(@p_id)", new { p_id = id }, ct);

    public async Task<IReadOnlyList<QuestionRow>> ListQuestionHistoryAsync(
        Guid companyId, Guid adId, string buyerUsername,
        CancellationToken ct = default)
    {
        var rows = await QueryFunctionAsync<QuestionRow>(
            "SELECT * FROM sp_questions_history(@p_company, @p_ad_id, @p_buyer)",
            new { p_company = companyId, p_ad_id = adId, p_buyer = buyerUsername }, ct);
        return rows.ToList();
    }

    public Task<int> CountQuestionsByAdAsync(Guid adId, CancellationToken ct = default) =>
        QueryFunctionScalarAsync<int>(
            "SELECT sp_questions_count_by_ad(@p_ad_id)::integer",
            new { p_ad_id = adId }, ct);

    private sealed record AdQuestionCount(Guid AdId, long Total);

    public async Task<IReadOnlyDictionary<Guid, int>> CountQuestionsByCompanyAsync(
        Guid companyId, CancellationToken ct = default)
    {
        var rows = await QueryFunctionAsync<AdQuestionCount>(
            "SELECT * FROM sp_questions_counts_by_ad(@p_company)",
            new { p_company = companyId }, ct);
        return rows.ToDictionary(r => r.AdId, r => (int)r.Total);
    }

    public async Task<Guid> CreateAnswerAsync(
        AdQuestionAnswerDto answer, CancellationToken ct = default)
    {
        var p = new DynamicParameters();
        p.Add("p_id", answer.Id == Guid.Empty ? Guid.CreateVersion7() : answer.Id, System.Data.DbType.Guid,
            System.Data.ParameterDirection.InputOutput);
        p.Add("p_question_id", answer.QuestionId);
        p.Add("p_answer_text", answer.AnswerText);
        p.Add("p_answered_by", answer.AnsweredBy);
        p.Add("p_source", answer.Source);
        p.Add("p_created_at", answer.CreatedAt);
        await ExecuteProcedureAsync(
            "CALL sp_question_answer_create(@p_id, @p_question_id, @p_answer_text, @p_answered_by, @p_source, @p_created_at)",
            p, ct);
        return p.Get<Guid>("p_id");
    }

    public Task CreateCompetitionReadingAsync(
        CompetitionReadingDto reading, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_competition_reading_create(@p_company, @p_ad_id, @p_catalog_product_id, @p_status, @p_price_to_win, @p_current_price, @p_visit_share, @p_competitors, @p_boosts, @p_winner_seller, @p_winner_price, @p_read_at)",
            new
            {
                p_company = reading.CompanyId,
                p_ad_id = reading.AdId,
                p_catalog_product_id = reading.CatalogProductId,
                p_status = reading.Status,
                p_price_to_win = reading.PriceToWin,
                p_current_price = reading.CurrentPrice,
                p_visit_share = reading.VisitShare,
                p_competitors = reading.CompetitorsSharingFirstPlace,
                p_boosts = reading.Boosts,
                p_winner_seller = reading.WinnerSeller,
                p_winner_price = reading.WinnerPrice,
                p_read_at = reading.ReadAt,
            }, ct);

    public async Task<IReadOnlyList<CompetitionReadingDto>> ListLatestCompetitionAsync(
        Guid companyId, CancellationToken ct = default)
    {
        var rows = await QueryDtosAsync<CompetitionReading, CompetitionReadingDto>(
            "SELECT * FROM sp_competition_latest(@p_company)",
            new { p_company = companyId }, ct);
        return rows.ToList();
    }

    public Task ReplacePriceDiagnosticAsync(
        PriceDiagnosticDto diagnostic, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_price_diagnostic_replace(@p_company, @p_ad_id, @p_kind, @p_severity, @p_reason, @p_suggested_price, @p_created_at)",
            new
            {
                p_company = diagnostic.CompanyId,
                p_ad_id = diagnostic.AdId,
                p_kind = diagnostic.Kind,
                p_severity = diagnostic.Severity,
                p_reason = diagnostic.Reason,
                p_suggested_price = diagnostic.SuggestedPrice,
                p_created_at = diagnostic.CreatedAt,
            }, ct);

    public async Task<IReadOnlyList<PriceDiagnosticDto>> ListPriceDiagnosticsAsync(
        Guid companyId, CancellationToken ct = default)
    {
        var rows = await QueryDtosAsync<PriceDiagnostic, PriceDiagnosticDto>(
            "SELECT * FROM sp_price_diagnostics_list(@p_company)",
            new { p_company = companyId }, ct);
        return rows.ToList();
    }

    public Task<string> GetUserPreferenceAsync(
        Guid companyId, string username, string key,
        CancellationToken ct = default) =>
        QueryFunctionScalarAsync<string>(
            "SELECT sp_user_preference_get(@p_company, @p_username, @p_key)",
            new { p_company = companyId, p_username = username, p_key = key }, ct);

    public Task SetUserPreferenceAsync(
        UserPreferenceDto preference, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_user_preference_set(@p_company, @p_username, @p_key, @p_value, @p_updated_at)",
            new
            {
                p_company = preference.CompanyId,
                p_username = preference.Username,
                p_key = preference.PreferenceKey,
                p_value = preference.PreferenceValue,
                p_updated_at = preference.UpdatedAt,
            }, ct);

    public Task SeedLocalDemoAsync(CancellationToken ct = default) =>
        ExecuteProcedureAsync("CALL sp_ml_local_seed_demo()", null, ct);
}
