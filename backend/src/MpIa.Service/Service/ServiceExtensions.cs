using AutoMapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MpIa.Repository;

namespace MpIa.Service;

/// <summary>Registra repositórios, AutoMapper, cache e todos os serviços.</summary>
public static class ServiceExtensions
{
    public static IServiceCollection AddServices(this IServiceCollection services)
    {
        services.AddRepositories();
        // Sem AutoMapper.Extensions.Microsoft.DependencyInjection (o
        // AddAutoMapper por Type vive lá, não no core 17): o mapper é
        // registrado à mão com o core — Mapper é thread-safe, pode ser
        // singleton, e os serviços continuam recebendo IMapper por DI.
        // No AutoMapper 15+ (incluindo o 17) o construtor de
        // MapperConfiguration exige um ILoggerFactory como 2º argumento
        // (o de 1 argumento foi removido) — resolve-se do próprio
        // container, sem pacote novo.
        services.AddSingleton<IMapper>(sp =>
            new MapperConfiguration(
                cfg => cfg.AddProfile<MappingProfile>(),
                sp.GetRequiredService<ILoggerFactory>()).CreateMapper());
        services.AddScoped<CacheService>();
        services.AddScoped<TokenService>();
        services.AddScoped<IMercadoLivreService, MercadoLivreService>();
        services.AddScoped<IIaCatalogacaoService, IaCatalogacaoService>();
        services.AddScoped<KeycloakProvisioningService>();
        services.AddScoped<AnuncioService>();
        services.AddScoped<LojaService>();
        services.AddScoped<UsuarioService>();
        services.AddScoped<ConfiguracaoService>();
        services.AddScoped<PrecoService>();
        services.AddScoped<RelatorioService>();
        services.AddScoped<SistemaService>();
        return services;
    }
}
