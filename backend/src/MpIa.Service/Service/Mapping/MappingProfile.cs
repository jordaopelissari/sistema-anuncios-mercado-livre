using AutoMapper;
using MpIa.Domain;
using MpIa.Repository;

namespace MpIa.Service;

/// <summary>
/// AutoMapper: separa a entidade do objeto transacional. Nenhum controller
/// recebe entidade; nenhum serviço devolve entidade para fora da camada.
/// As entidades falam português (Titulo, LojaId) e os DTOs falam o
/// protocolo do front (Title, StoreId) — o mapeamento é explícito aqui.
/// </summary>
public class MappingProfile : Profile
{
    public MappingProfile()
    {
        CreateMap<Anuncio, AnuncioDto>()
            .ForMember(d => d.Title, o => o.MapFrom(s => s.Titulo))
            .ForMember(d => d.PhotoKey, o => o.MapFrom(s => s.FotoKey))
            .ForMember(d => d.Price, o => o.MapFrom(s => s.Preco))
            .ForMember(d => d.Stock, o => o.MapFrom(s => s.Estoque))
            .ForMember(d => d.Barcode, o => o.MapFrom(s => s.CodigoBarras))
            .ForMember(d => d.PartNumber, o => o.MapFrom(s => s.PartNumber))
            .ForMember(d => d.OemCode, o => o.MapFrom(s => s.CodigoOem))
            .ForMember(d => d.MlId, o => o.MapFrom(s => s.MlId))
            .ForMember(d => d.Stage, o => o.MapFrom(s => s.Estagio))
            .ForMember(d => d.Notes, o => o.MapFrom(s => s.Observacoes))
            .ForMember(d => d.TemplateVersion, o => o.MapFrom(s => s.TemplateVersao))
            .ForMember(d => d.TemplateEnabled, o => o.MapFrom(s => s.TemplateAtivo))
            .ForMember(d => d.TemplateOutdated, o => o.MapFrom(s => s.TemplateOutdated))
            .ForMember(d => d.TemplateRepublishedAt, o => o.MapFrom(s => s.TemplateRepublicadoEm))
            .ForMember(d => d.MarketPrice, o => o.MapFrom(s => s.PrecoMercado))
            .ForMember(d => d.MlSyncStatus, o => o.MapFrom(s => s.MlSyncStatus))
            .ForMember(d => d.MlSyncMessage, o => o.MapFrom(s => s.MlSyncMensagem))
            .ForMember(d => d.CreatedAt, o => o.MapFrom(s => s.CriadoEm))
            .ForMember(d => d.UpdatedAt, o => o.MapFrom(s => s.AtualizadoEm));

        CreateMap<LiberacaoUsuario, UserPermissionsDto>()
            .ForMember(d => d.CreateAds, o => o.MapFrom(s => s.CriarAnuncios))
            .ForMember(d => d.PublishAds, o => o.MapFrom(s => s.PublicarAnuncios))
            .ForMember(d => d.ChangePrice, o => o.MapFrom(s => s.AlterarPreco))
            .ForMember(d => d.EditIdentity, o => o.MapFrom(s => s.EditarIdentidade))
            .ForMember(d => d.EditBanner, o => o.MapFrom(s => s.EditarBanner))
            .ForMember(d => d.EditMargin, o => o.MapFrom(s => s.EditarMargem))
            .ForMember(d => d.EditPhotoLimit, o => o.MapFrom(s => s.EditarLimiteFotos))
            .ForMember(d => d.EditAiThreshold, o => o.MapFrom(s => s.EditarIndiceIa))
            .ForMember(d => d.ValidatePrice, o => o.MapFrom(s => s.ValidarPreco))
            .ForMember(d => d.ViewReports, o => o.MapFrom(s => s.VerRelatorios));

        CreateMap<SolicitacaoCredencial, CredentialRequestDto>()
            .ForMember(d => d.StoreId, o => o.MapFrom(s => s.LojaId))
            .ForMember(d => d.Kind, o => o.MapFrom(s => s.Tipo))
            .ForMember(d => d.NewUsername, o => o.MapFrom(s => s.NovoUsername))
            .ForMember(d => d.CreatedAt, o => o.MapFrom(s => s.CriadoEm));

        CreateMap<CatalogoConsulta, CatalogProductDto>()
            .ForMember(d => d.Title, o => o.MapFrom(s => s.Titulo))
            .ForMember(d => d.Vehicle, o => o.MapFrom(s => s.Veiculo))
            .ForMember(d => d.Years, o => o.MapFrom(s => s.Anos))
            .ForMember(d => d.Side, o => o.MapFrom(s => s.Lado))
            .ForMember(d => d.Condition, o => o.MapFrom(s => s.Condicao))
            .ForMember(d => d.PartNumber, o => o.MapFrom(s => s.PartNumber))
            .ForMember(d => d.Oem, o => o.MapFrom(s => s.Oem))
            .ForMember(d => d.Price, o => o.MapFrom(s => s.Preco))
            .ForMember(d => d.Stock, o => o.MapFrom(s => s.Estoque))
            .ForMember(d => d.Barcode, o => o.MapFrom(s => s.CodigoBarras))
            .ForMember(d => d.PhotoKey, o => o.MapFrom(s => s.FotoKey));

        CreateMap<ContagensSistema, ContagensDto>();

        CreateMap<RepublicacaoItem, RepublishItemDto>()
            .ForMember(d => d.Message, o => o.MapFrom(s => s.Mensagem));

        CreateMap<Loja, LojaDto>()
            .ForMember(d => d.Name, o => o.MapFrom(s => s.Nome))
            .ForMember(d => d.CustomLogoUrl, o => o.MapFrom(s =>
                s.LogoPersonalizadoKey == null
                    ? null : "/api/arquivos/" + s.LogoPersonalizadoKey))
            .ForMember(d => d.ManagerUsername, o => o.MapFrom(s => s.SuperUsuarioUsername))
            .ForMember(d => d.ManagerEmail, o => o.MapFrom(s => s.SuperUsuarioEmail))
            .ForMember(d => d.ManagerDisabled, o => o.MapFrom(s => s.SuperUsuarioDesativado))
            .ForMember(d => d.Active, o => o.MapFrom(s => s.Ativa))
            .ForMember(d => d.InactiveReason, o => o.MapFrom(s => s.MotivoInativa))
            .ForMember(d => d.Members, o => o.MapFrom(s => s.Membros))
            .ForMember(d => d.UserCount, o => o.MapFrom(s => s.Membros.Length))
            .ForMember(d => d.UserLimit, o => o.MapFrom(_ => 10));
    }
}
