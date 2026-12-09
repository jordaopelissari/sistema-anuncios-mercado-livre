using Microsoft.Extensions.DependencyInjection;

namespace MpIa.Repository;

/// <summary>Registra a fábrica de conexões e todos os repositórios (scoped,
/// uma conexão por operação — o Dapper abre/fecha por chamada).</summary>
public static class RepositoryExtensions
{
    public static IServiceCollection AddRepositories(this IServiceCollection services)
    {
        services.AddSingleton<IDbConnectionFactory, NpgsqlConnectionFactory>();
        services.AddScoped<IAnuncioRepository, AnuncioRepository>();
        services.AddScoped<ILojaRepository, LojaRepository>();
        services.AddScoped<IUsuarioRepository, UsuarioRepository>();
        services.AddScoped<IConfiguracaoRepository, ConfiguracaoRepository>();
        services.AddScoped<ICatalogoRepository, CatalogoRepository>();
        services.AddScoped<IArquivoRepository, ArquivoRepository>();
        services.AddScoped<ISistemaRepository, SistemaRepository>();
        return services;
    }
}
