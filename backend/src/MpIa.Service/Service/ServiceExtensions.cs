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
        // Every integration call passes the rate limiter (per-company
        // pacing + per-company and global concurrency ceilings),
        // local/mock included, so the simulation never floods and
        // production cannot either. In memory by default; with
        // Cache:Provider = "Redis" the pacing state is shared through
        // Redis (several API instances, one limit), falling back to
        // memory if Redis is unavailable.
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
        // Real integration pieces: token crypto (AES-GCM + signed
        // state), per-company seller token (singleton cache/locks)
        // and the connection/import/webhook service. Registered in
        // both modes; in local mode they refuse to call Mercado Livre.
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
        // Public signup + payment hook: AlwaysPaid today, the real
        // checkout swaps IPaymentVerificationService only.
        services.AddScoped<IPaymentVerificationService,
            AlwaysPaidPaymentVerificationService>();
        services.AddScoped<ISignupService, SignupService>();
        // Turnstile captcha for the public endpoints: disabled when
        // Security:Turnstile:SecretKey is empty (dev), fail-closed
        // when the secret is configured by environment (production).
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
