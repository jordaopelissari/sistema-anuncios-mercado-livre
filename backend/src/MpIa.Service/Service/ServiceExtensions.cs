using AutoMapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MpIa.Domain;
using MpIa.Repository;

namespace MpIa.Service;

/// <summary>Registers repositories, AutoMapper, cache and all services.</summary>
public static class ServiceExtensions
{
    public static IServiceCollection AddServices(
        this IServiceCollection services, IConfiguration config)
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
        // Mercado Livre integration switch: UseLocalIntegration=true
        // (default) runs the local/mock implementation; false runs the
        // real API client. Same interface either way.
        services.AddHttpClient("mercadolivre");
        if (config.GetValue("MercadoLivre:UseLocalIntegration", true))
            services.AddScoped<IMercadoLivreIntegrationService,
                LocalMercadoLivreIntegrationService>();
        else
            services.AddScoped<IMercadoLivreIntegrationService,
                MercadoLivreApiIntegrationService>();
        services.AddScoped<IMercadoLivreSyncService, MercadoLivreSyncService>();
        services.AddScoped<IQuestionService, QuestionService>();
        services.AddScoped<IUserPreferenceService, UserPreferenceService>();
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
