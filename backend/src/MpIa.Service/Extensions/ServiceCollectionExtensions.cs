using AutoMapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MpIa.Domain.Interfaces;
using MpIa.Domain.Profiles;
using MpIa.Repository.Extensions;
using MpIa.Repository.Profiles;
using MpIa.Service.ExternalServices;
using MpIa.Service.ExternalServices.MercadoLivre;
using MpIa.Service.Services;

namespace MpIa.Service.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddFarolMlServices(
        this IServiceCollection services, IConfiguration config)
    {
        services.AddRepositories();
        services.AddSingleton<IMapper>(sp =>
            new MapperConfiguration(
                cfg =>
                {
                    cfg.AddProfile<EntityMappingProfile>();
                    cfg.AddProfile<DtoMappingProfile>();
                },
                sp.GetRequiredService<ILoggerFactory>()).CreateMapper());
        services.AddScoped<ICacheService, CacheService>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IFileService, FileService>();
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddScoped<ISeedService, SeedService>();
        services.AddScoped<IDatabaseBootstrapService, DatabaseBootstrapService>();
        services.AddScoped<IAdService, AdService>();
        services.AddScoped<ICompanyService, CompanyService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<ISettingsService, SettingsService>();
        services.AddScoped<IPriceService, PriceService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<ISystemService, SystemService>();
        services.AddScoped<IQuestionService, QuestionService>();
        services.AddScoped<IUserPreferenceService, UserPreferenceService>();
        services.AddScoped<ISignupService, SignupService>();
        services.AddScoped<IPaymentVerificationService,
            AlwaysPaidPaymentVerificationService>();
        services.AddScoped<ICatalogAiService, CatalogAiService>();
        services.AddScoped<IKeycloakProvisioningService,
            KeycloakProvisioningService>();
        services.AddScoped<ITurnstileValidator, TurnstileValidator>();
        services.AddHttpClient("keycloak-admin");
        services.AddHttpClient("turnstile");
        services.AddMercadoLivre(config);
        return services;
    }

    private static IServiceCollection AddMercadoLivre(
        this IServiceCollection services, IConfiguration config)
    {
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
        services.AddSingleton<IMercadoLivreTokenCrypto,
            MercadoLivreTokenCrypto>();
        services.AddSingleton<IMercadoLivreTokenService,
            MercadoLivreTokenService>();
        services.AddScoped<IMercadoLivreConnectionService,
            MercadoLivreConnectionService>();
        services.AddScoped<IMercadoLivreSyncService,
            MercadoLivreSyncService>();
        return services;
    }
}
