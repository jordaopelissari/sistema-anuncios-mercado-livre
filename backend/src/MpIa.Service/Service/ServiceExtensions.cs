using AutoMapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MpIa.Domain;
using MpIa.Repository;

namespace MpIa.Service;

public static class ServiceExtensions
{
    public static IServiceCollection AddServices(
        this IServiceCollection services, IConfiguration config)
    {
        services.AddRepositories();

        services.AddSingleton<IMapper>(sp =>
            new MapperConfiguration(
                cfg => cfg.AddProfile<MappingProfile>(),
                sp.GetRequiredService<ILoggerFactory>()).CreateMapper());
        services.AddScoped<CacheService>();
        services.AddScoped<TokenService>();
        services.AddScoped<IMercadoLibreService, MercadoLibreService>();

        services.AddHttpClient("mercadolivre");

        services.AddSingleton<MercadoLivreRateLimitOptionsProvider>();
        services.AddSingleton<InMemoryMercadoLivreRateLimiter>();
        if (string.Equals(config["Cache:Provider"], "Redis",
                StringComparison.OrdinalIgnoreCase))
            services.AddSingleton<IMercadoLivreRateLimiter,
                RedisMercadoLivreRateLimiter>();
        else
            services.AddSingleton<IMercadoLivreRateLimiter>(sp =>
                sp.GetRequiredService<InMemoryMercadoLivreRateLimiter>());
        if (config.GetValue("MercadoLivre:UseLocalIntegration", true))
            services.AddScoped<LocalMercadoLivreIntegrationService>();
        else
            services.AddScoped<MercadoLivreApiIntegrationService>();
        services.AddScoped<IMercadoLivreIntegrationService>(sp =>
            new RateLimitedMercadoLivreIntegrationService(
                config.GetValue("MercadoLivre:UseLocalIntegration", true)
                    ? sp.GetRequiredService<LocalMercadoLivreIntegrationService>()
                    : sp.GetRequiredService<MercadoLivreApiIntegrationService>(),
                sp.GetRequiredService<IMercadoLivreRateLimiter>()));
        services.AddScoped<IMercadoLivreSyncService, MercadoLivreSyncService>();

        services.AddSingleton<MercadoLivreTokenCrypto>();
        services.AddSingleton<MercadoLivreTokenService>();
        services.AddScoped<IMercadoLivreConnectionService,
            MercadoLivreConnectionService>();
        services.AddScoped<IQuestionService, QuestionService>();
        services.AddScoped<IUserPreferenceService, UserPreferenceService>();
        services.AddScoped<ICatalogAiService, CatalogAiService>();
        services.AddScoped<KeycloakProvisioningService>();
        services.AddScoped<IAdService, AdService>();
        services.AddScoped<ICompanyService, CompanyService>();

        services.AddScoped<IPaymentVerificationService,
            AlwaysPaidPaymentVerificationService>();
        services.AddScoped<ISignupService, SignupService>();

        services.AddHttpClient("turnstile");
        services.AddScoped<ITurnstileValidator, TurnstileValidator>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<ISettingsService, SettingsService>();
        services.AddScoped<IPriceService, PriceService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<ISystemService, SystemService>();
        return services;
    }
}
