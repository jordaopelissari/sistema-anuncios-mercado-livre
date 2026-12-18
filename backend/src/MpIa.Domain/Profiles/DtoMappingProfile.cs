using AutoMapper;

namespace MpIa.Domain.Profiles;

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
    }
}
