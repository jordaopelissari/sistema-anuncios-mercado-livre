using Microsoft.Extensions.DependencyInjection;
using MpIa.Repository;

namespace MpIa.Service;

/// <summary>Registra repositórios, AutoMapper, cache e todos os serviços.</summary>
public static class ServiceExtensions
{
    public static IServiceCollection AddServices(this IServiceCollection services)
    {
        services.AddRepositories();
        services.AddAutoMapper(typeof(MappingProfile));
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
