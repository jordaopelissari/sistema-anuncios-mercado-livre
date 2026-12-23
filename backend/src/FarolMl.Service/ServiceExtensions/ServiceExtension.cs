using AutoMapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using FarolMl.Domain.Interfaces;
using FarolMl.Domain.Profiles;
using FarolMl.Repository.Profiles;
using FarolMl.Service.ExternalServices;
using FarolMl.Service.ExternalServices.MercadoLivre;
using FarolMl.Service.ExternalServices.MercadoPago;
using FarolMl.Service.Services;

namespace FarolMl.Service.ServiceExtensions;

public static class ServiceExtension
{
    public static IServiceCollection AddServices(
        this IServiceCollection services, IConfiguration config)
    {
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
        services.AddScoped<IDeviceRiskService, DeviceRiskService>();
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
        services.AddScoped<IPostSaleService, PostSaleService>();
        services.AddScoped<IUserPreferenceService, UserPreferenceService>();
        services.AddScoped<ISignupService, SignupService>();
        services.AddScoped<IManagerAccessLinkService,
            ManagerAccessLinkService>();
        services.AddScoped<IPaymentVerificationService,
            ConfigurablePaymentVerificationService>();
        services.AddScoped<IPaymentCheckoutService,
            PaymentCheckoutService>();
        services.AddScoped<IPaymentWebhookService,
            PaymentWebhookService>();
        services.AddScoped<IPaymentReconciliationService,
            PaymentReconciliationService>();
        services.AddScoped<IMercadoPagoGatewayService,
            MercadoPagoGatewayService>();
        services.AddHttpClient("mercadopago", client =>
            client.Timeout = TimeSpan.FromSeconds(15));
        services.AddScoped<ICatalogAiService, CatalogAiService>();
        services.AddScoped<IKeycloakProvisioningService,
            KeycloakProvisioningService>();
        services.AddScoped<ITurnstileValidator, TurnstileValidator>();
        services.AddScoped<IKeycloakBffService, KeycloakBffService>();
        services.AddHttpClient("keycloak-admin");
        services.AddHttpClient("keycloak-bff");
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
        services.AddScoped<IMercadoLivreLinkGateService,
            MercadoLivreLinkGateService>();
        services.AddScoped<IMercadoLivreConnectionService,
            MercadoLivreConnectionService>();
        services.AddScoped<IMercadoLivreSyncService,
            MercadoLivreSyncService>();
        services.AddScoped<IMercadoLivreOutboxService,
            MercadoLivreOutboxService>();
        services.AddScoped<IMercadoLivreTestUserService,
            MercadoLivreTestUserService>();
        return services;
    }
}
