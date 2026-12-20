using AutoMapper;

namespace FarolMl.Domain.Profiles;

public sealed class DtoMappingProfile : Profile
{
    public DtoMappingProfile()
    {
        CreateMap<SystemCounts, CountsDto>()
            .ConstructUsing(s => new CountsDto(
                s.Companies, s.Users, s.Credentials, s.Ads,
                s.Requests, s.CatalogItems, s.Files));
        CreateMap<RepublishItem, RepublishItemDto>()
            .ConstructUsing(s => new RepublishItemDto(
                s.Id, s.Republished, s.Message));

        CreateMap<AdDto, AdResponseDto>()
            .ConstructUsing(s => new AdResponseDto(
                s.Id, s.Title, s.PhotoKey, s.Price, s.Stock, s.Sku,
                s.Barcode, s.PartNumber, s.OemCode, s.MlId, s.Stage,
                s.Notes, s.TemplateVersion, s.TemplateActive,
                s.TemplateOutdated, s.TemplateRepublishedAt, s.MarketPrice,
                s.MlSyncStatus, s.MlSyncMessage, s.CreatedAt, s.UpdatedAt,
                s.Condition, s.CatalogProductId, s.CatalogListing,
                s.Visits, s.SalesCount))
            .ForMember(d => d.TemplateEnabled, o => o.MapFrom(s => s.TemplateActive));

        CreateMap<UserPermissionDto, UserPermissionsDto>()
            .ConstructUsing(s => new UserPermissionsDto(
                s.Username, s.Email, s.CanCreateAds, s.CanPublishAds,
                s.CanChangePrice, s.CanEditIdentity, s.CanEditBanner,
                s.CanEditMargin, s.CanEditPhotoLimit, s.CanEditAiIndex,
                s.CanValidatePrice, s.CanViewReports,
                s.CanAnswerQuestions, s.CanUseAnswerSuggestion,
                s.CanConnectMercadoLivre, s.CanUseBarcodeLookup,
                s.CanUseCatalogDispute, s.CanUseAiPhoto,
                s.ConnectionMethod,
                s.SecondFactor == "totp" ? "totp" : "none"));

        CreateMap<CredentialRequestDto, CredentialRequestResponseDto>()
            .ConstructUsing(s => new CredentialRequestResponseDto(
                s.Id, s.CompanyId, s.Username, s.Type, s.NewUsername,
                s.Status, s.CreatedAt));

        CreateMap<CatalogItemDto, CatalogProductDto>()
            .ConstructUsing(s => new CatalogProductDto(
                s.Title, s.Vehicle, s.Years, s.Side, s.Condition, s.PartNumber,
                s.Oem, s.Price, s.Stock, s.Sku, s.Barcode, s.PhotoKey));



        CreateMap<CompanyDto, CompanyResponseDto>()
            .ConstructUsing(s => new CompanyResponseDto(
                s.Id, s.Slug, s.Name, s.Tagline, s.Theme, s.Logo,
                s.CustomLogoKey == null
                    ? "" : "/api/v1/files/" + s.CustomLogoKey,
                s.SuperUserUsername, s.SuperUserEmail,
                s.SuperUserDisabled, s.Active, s.InactiveReason,
                s.Members, s.Members.Length, 10,
                s.MlRequestsPerSecondOverride,
                s.MlMaxConcurrentOverride, s.Plan))
            .ForMember(d => d.CustomLogoUrl, o => o.MapFrom(s =>
                s.CustomLogoKey == null
                    ? "" : "/api/v1/files/" + s.CustomLogoKey))
            .ForMember(d => d.UserCount, o => o.MapFrom(s => s.Members.Length))
            .ForMember(d => d.UserLimit, o => o.MapFrom(_ => 10));
    }
}
