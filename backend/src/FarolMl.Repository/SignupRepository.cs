using AutoMapper;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;
using FarolMl.Repository.Base;

using FarolMl.Repository.Entities;

namespace FarolMl.Repository;

public sealed class SignupRepository(IDbConnectionFactory factory, IMapper mapper)
    : RepositoryBase(factory, mapper), ISignupRepository
{
    public Task<bool> CreateCompanyAsync(
        CompanyDto company, UserPermissionDto permission, string passwordHash,
        DateTime now, CancellationToken ct = default) =>
        QueryFunctionScalarAsync<bool>(
            "SELECT sp_signup_create_company(@p_company_id, @p_slug, @p_company_name, @p_tagline, @p_email, @p_plan, @p_create_ads, @p_publish_ads, @p_change_price, @p_edit_identity, @p_edit_banner, @p_edit_margin, @p_edit_photo_limit, @p_edit_ai_index, @p_validate_price, @p_view_reports, @p_answer_questions, @p_use_answer_suggestion, @p_connect_mercado_livre, @p_use_barcode_lookup, @p_use_catalog_dispute, @p_use_ai_photo, @p_connection_method, @p_second_factor, @p_password_hash, @p_now)",
            new
            {
                p_company_id = company.Id,
                p_slug = company.Slug,
                p_company_name = company.Name,
                p_tagline = company.Tagline,
                p_email = company.SuperUserEmail,
                p_plan = company.Plan,
                p_create_ads = permission.CanCreateAds,
                p_publish_ads = permission.CanPublishAds,
                p_change_price = permission.CanChangePrice,
                p_edit_identity = permission.CanEditIdentity,
                p_edit_banner = permission.CanEditBanner,
                p_edit_margin = permission.CanEditMargin,
                p_edit_photo_limit = permission.CanEditPhotoLimit,
                p_edit_ai_index = permission.CanEditAiIndex,
                p_validate_price = permission.CanValidatePrice,
                p_view_reports = permission.CanViewReports,
                p_answer_questions = permission.CanAnswerQuestions,
                p_use_answer_suggestion = permission.CanUseAnswerSuggestion,
                p_connect_mercado_livre = permission.CanConnectMercadoLivre,
                p_use_barcode_lookup = permission.CanUseBarcodeLookup,
                p_use_catalog_dispute = permission.CanUseCatalogDispute,
                p_use_ai_photo = permission.CanUseAiPhoto,
                p_connection_method = permission.ConnectionMethod,
                p_second_factor = permission.SecondFactor,
                p_password_hash = passwordHash,
                p_now = now,
            }, ct);
}
