using AutoMapper;
using Dapper;
using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

using FarolMl.Repository.Base;

using FarolMl.Repository.Entities;

namespace FarolMl.Repository;

public sealed class UserRepository(IDbConnectionFactory factory, IMapper mapper)
    : RepositoryBase(factory, mapper), IUserRepository
{
    public async Task<IReadOnlyList<UserPermissionDto>> ListPermissionsAsync(
        Guid companyId, CancellationToken ct = default)
    {
        var rows = await QueryDtosAsync<UserPermission, UserPermissionDto>(
            "SELECT * FROM sp_users_list(@p_company)", new { p_company = companyId }, ct);
        return rows.ToList();
    }

    public Task SavePermissionAsync(UserPermissionDto permission, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_permission_save(@p_company, @p_username, @p_email, @p_create_ads, @p_publish_ads, @p_change_price, @p_edit_identity, @p_edit_banner, @p_edit_margin, @p_edit_photo_limit, @p_edit_ai_index, @p_validate_price, @p_view_reports, @p_answer_questions, @p_use_answer_suggestion, @p_connect_mercado_livre, @p_use_barcode_lookup, @p_use_catalog_dispute, @p_use_ai_photo, @p_connection_method, @p_second_factor, @p_updated_at)",
            new
            {
                p_company = permission.CompanyId, p_username = permission.Username, p_email = permission.Email,
                p_create_ads = permission.CanCreateAds, p_publish_ads = permission.CanPublishAds,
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
                p_updated_at = permission.UpdatedAt ?? DateTime.UtcNow,
            }, ct);

    public Task DeletePermissionAsync(Guid companyId, string username, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_permission_delete(@p_company, @p_username)",
            new { p_company = companyId, p_username = username }, ct);

    public Task CascadeSuperUserAsync(Guid companyId, string username, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_permission_cascade_super_user(@p_company, @p_username)",
            new { p_company = companyId, p_username = username }, ct);

    public Task SaveConnectionAsync(Guid companyId, string username,
        string connectionMethod, string secondFactor,
        CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_user_connection_save(@p_company, @p_username, @p_connection_method, @p_second_factor, @p_updated_at)",
            new
            {
                p_company = companyId, p_username = username,
                p_connection_method = connectionMethod,
                p_second_factor = secondFactor,
                p_updated_at = DateTime.UtcNow,
            }, ct);

    public Task<CredentialDto?> GetCredentialAsync(string username, CancellationToken ct = default) =>
        QueryDtoAsync<Credential, CredentialDto>(
            "SELECT * FROM sp_credential_get(@p_username)", new { p_username = username }, ct);

    public Task SaveCredentialAsync(CredentialDto credential, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_credential_save(@p_username, @p_company_id, @p_role, @p_password_hash, @p_updated_at)",
            new
            {
                p_username = credential.Username, p_company_id = credential.CompanyId, p_role = credential.Role,
                p_password_hash = credential.PasswordHash, p_updated_at = credential.UpdatedAt,
            }, ct);

    public Task RenameCredentialAsync(string oldUsername, string newUsername, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_credential_rename(@p_old_username, @p_new_username)",
            new { p_old_username = oldUsername, p_new_username = newUsername }, ct);

    public async Task<IReadOnlyList<CredentialRequestDto>> ListRequestsAsync(CancellationToken ct = default)
    {
        var rows = await QueryDtosAsync<CredentialRequest, CredentialRequestDto>(
            "SELECT * FROM sp_credential_requests_list()", null, ct);
        return rows.ToList();
    }

    public async Task<Guid> CreateRequestAsync(CredentialRequestDto request, CancellationToken ct = default)
    {
        var p = new DynamicParameters();
        p.Add("p_id", Guid.CreateVersion7(), System.Data.DbType.Guid,
            System.Data.ParameterDirection.InputOutput);
        p.Add("p_company", request.CompanyId);
        p.Add("p_username", request.Username);
        p.Add("p_type", request.Type);
        p.Add("p_new_username", request.NewUsername);
        p.Add("p_status", request.Status);
        p.Add("p_created_at", request.CreatedAt);
        await ExecuteProcedureAsync(
            "CALL sp_credential_request_create(@p_id, @p_company, @p_username, @p_type, @p_new_username, @p_status, @p_created_at)",
            p, ct);
        return p.Get<Guid>("p_id");
    }

    public Task ResolveRequestAsync(Guid id, string status, string username, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_credential_request_resolve(@p_id, @p_status, @p_username)",
            new { p_id = id, p_status = status, p_username = username }, ct);
}
