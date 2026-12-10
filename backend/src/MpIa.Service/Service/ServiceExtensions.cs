using AutoMapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MpIa.Domain;
using MpIa.Repository;

namespace MpIa.Service;

/// <summary>Registers repositories, AutoMapper, cache and all services.</summary>
public static class ServiceExtensions
{
    public static IServiceCollection AddServices(this IServiceCollection services)
    {
        services.AddRepositories();
        // Without AutoMapper.Extensions.Microsoft.DependencyInjection (the
        // AddAutoMapper by Type lives there, not in core 17): the mapper is
        // registered by hand with the core — Mapper is thread-safe, it can
        // be a singleton, and services keep receiving IMapper via DI.
        // In AutoMapper 15+ (including 17) the MapperConfiguration
        // constructor requires an ILoggerFactory as its 2nd argument (the
        // 1-argument one was removed) — resolved from the container
        // itself, with no new package.
        services.AddSingleton<IMapper>(sp =>
            new MapperConfiguration(
                cfg => cfg.AddProfile<MappingProfile>(),
                sp.GetRequiredService<ILoggerFactory>()).CreateMapper());
        services.AddScoped<CacheService>();
        services.AddScoped<TokenService>();
        services.AddScoped<IMercadoLibreService, MercadoLibreService>();
        services.AddScoped<ICatalogAiService, CatalogAiService>();
        services.AddScoped<KeycloakProvisioningService>();
        services.AddScoped<IAdService, AdService>();
        services.AddScoped<ICompanyService, CompanyService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<ISettingsService, SettingsService>();
        services.AddScoped<IPriceService, PriceService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<ISystemService, SystemService>();
        return services;
    }
}
