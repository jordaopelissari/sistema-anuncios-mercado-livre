using Microsoft.Extensions.DependencyInjection;
using MpIa.Domain;

using MpIa.Domain.Interfaces;

namespace MpIa.Repository.Extensions;

public static class RepositoryExtensions
{
    public static IServiceCollection AddRepositories(this IServiceCollection services)
    {
        services.AddSingleton<IDbConnectionFactory, NpgsqlConnectionFactory>();
        services.AddScoped<IAdRepository, AdRepository>();
        services.AddScoped<ICompanyRepository, CompanyRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ISettingsRepository, SettingsRepository>();
        services.AddScoped<ICatalogRepository, CatalogRepository>();
        services.AddScoped<IFileRepository, FileRepository>();
        services.AddScoped<ISystemRepository, SystemRepository>();
        services.AddScoped<IMercadoLivreRepository, MercadoLivreRepository>();
        services.AddScoped<IMlConnectionRepository, MlConnectionRepository>();
        services.AddScoped<ISignupRepository, SignupRepository>();
        return services;
    }
}
