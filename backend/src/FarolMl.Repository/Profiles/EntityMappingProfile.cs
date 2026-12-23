using AutoMapper;
using FarolMl.Domain;
using FarolMl.Repository.Entities;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Repository.Profiles;

public sealed class EntityMappingProfile : Profile
{
    public EntityMappingProfile()
    {
        CreateMap<Ad, AdDto>();
        CreateMap<AdQuestion, AdQuestionDto>();
        CreateMap<AdQuestionAnswer, AdQuestionAnswerDto>();
        CreateMap<CatalogItem, CatalogItemDto>();
        CreateMap<Company, CompanyDto>();
        CreateMap<CompetitionReading, CompetitionReadingDto>();
        CreateMap<Credential, CredentialDto>();
        CreateMap<CredentialRequest, CredentialRequestDto>();
        CreateMap<ManagerAccessSession, ManagerAccessSessionDto>();
        CreateMap<MlConnection, MlConnectionDto>();
        CreateMap<MlImportJob, MlImportJobDto>();
        CreateMap<MlWebhookEvent, MlWebhookEventDto>();
        CreateMap<PaymentCheckout, PaymentCheckoutDto>();
        CreateMap<MlOutboxCommand, MlOutboxCommandDto>();
        CreateMap<PriceDiagnostic, PriceDiagnosticDto>();
        CreateMap<PostSaleConversation, PostSaleConversationDto>();
        CreateMap<PostSaleMessage, PostSaleMessageDto>();
        CreateMap<Settings, SettingsDto>();
        CreateMap<StoredFile, StoredFileDto>();
        CreateMap<UserPermission, UserPermissionDto>();
        CreateMap<UserPreference, UserPreferenceDto>();

    }
}
