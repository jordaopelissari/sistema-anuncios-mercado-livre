using AutoMapper;
using MpIa.Domain;

namespace MpIa.Service;

/// <summary>
/// AutoMapper: separates the entity from the transfer object. No controller
/// receives an entity; no service returns an entity outside the layer.
///
/// The DTOs are positional records (primary constructor only, no
/// parameterless constructor) and AutoMapper 17 cannot match the
/// constructor parameters with the entity properties without help — without
/// ConstructUsing it demands a parameterless constructor and the map
/// breaks with AutoMapperMappingException at runtime. That is why each
/// map builds the DTO explicitly. Property names now match the entity
/// names (Title, CompanyId...), so no ForMember is needed except where
/// the value is computed (CompanyDto's logo URL, user count and limit).
/// </summary>
public class MappingProfile : Profile
{
    public MappingProfile()
    {
        CreateMap<Ad, AdDto>()
            .ConstructUsing(s => new AdDto(
                s.Id, s.Title, s.PhotoKey, s.Price, s.Stock, s.Sku,
                s.Barcode, s.PartNumber, s.OemCode, s.MlId, s.Stage,
                s.Notes, s.TemplateVersion, s.TemplateActive,
                s.TemplateOutdated, s.TemplateRepublishedAt, s.MarketPrice,
                s.MlSyncStatus, s.MlSyncMessage, s.CreatedAt, s.UpdatedAt,
                s.Condition, s.CatalogProductId, s.CatalogListing,
                s.Visits, s.SalesCount))
            .ForMember(d => d.TemplateEnabled, o => o.MapFrom(s => s.TemplateActive));

        CreateMap<UserPermission, UserPermissionsDto>()
            .ConstructUsing(s => new UserPermissionsDto(
                s.Username, s.Email, s.CanCreateAds, s.CanPublishAds,
                s.CanChangePrice, s.CanEditIdentity, s.CanEditBanner,
                s.CanEditMargin, s.CanEditPhotoLimit, s.CanEditAiIndex,
                s.CanValidatePrice, s.CanViewReports,
                s.CanAnswerQuestions, s.CanUseAnswerSuggestion,
                s.CanConnectMercadoLivre, s.CanUseBarcodeLookup,
                s.CanUseCatalogDispute, s.CanUseAiPhoto,
                s.ConnectionMethod, s.SecondFactor));

        CreateMap<CredentialRequest, CredentialRequestDto>()
            .ConstructUsing(s => new CredentialRequestDto(
                s.Id, s.CompanyId, s.Username, s.Type, s.NewUsername,
                s.Status, s.CreatedAt));

        CreateMap<CatalogItem, CatalogProductDto>()
            .ConstructUsing(s => new CatalogProductDto(
                s.Title, s.Vehicle, s.Years, s.Side, s.Condition, s.PartNumber,
                s.Oem, s.Price, s.Stock, s.Sku, s.Barcode, s.PhotoKey));

        CreateMap<SystemCounts, CountsDto>()
            .ConstructUsing(s => new CountsDto(
                s.Companies, s.Users, s.Credentials, s.Ads,
                s.Requests, s.CatalogItems, s.Files));

        CreateMap<RepublishItem, RepublishItemDto>()
            .ConstructUsing(s => new RepublishItemDto(s.Id, s.Republished, s.Message));

        CreateMap<Company, CompanyDto>()
            .ConstructUsing(s => new CompanyDto(
                s.Id, s.Name, s.Tagline, s.Theme, s.Logo,
                s.CustomLogoKey.Length == 0
                    ? "" : "/api/files/" + s.CustomLogoKey,
                s.SuperUserUsername, s.SuperUserEmail,
                s.SuperUserDisabled, s.Active, s.InactiveReason,
                s.Members, s.Members.Length, 10,
                s.MlRequestsPerSecondOverride,
                s.MlMaxConcurrentOverride, s.Plan))
            .ForMember(d => d.CustomLogoUrl, o => o.MapFrom(s =>
                s.CustomLogoKey.Length == 0
                    ? "" : "/api/files/" + s.CustomLogoKey))
            .ForMember(d => d.UserCount, o => o.MapFrom(s => s.Members.Length))
            .ForMember(d => d.UserLimit, o => o.MapFrom(_ => 10));
    }
}
