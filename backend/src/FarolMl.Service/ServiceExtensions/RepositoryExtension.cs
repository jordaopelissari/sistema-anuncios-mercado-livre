using Microsoft.Extensions.DependencyInjection;
using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

using FarolMl.Repository;

namespace FarolMl.Service.ServiceExtensions;

public static class RepositoryExtension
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
        services.AddScoped<IMlOutboxRepository, MlOutboxRepository>();
        services.AddScoped<IPostSaleRepository, PostSaleRepository>();
        services.AddScoped<ISignupRepository, SignupRepository>();
        services.AddScoped<IManagerAccessLinkRepository,
            ManagerAccessLinkRepository>();
        services.AddScoped<IPaymentCheckoutRepository,
            PaymentCheckoutRepository>();
        return services;
    }
}
