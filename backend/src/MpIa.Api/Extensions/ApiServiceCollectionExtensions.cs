using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;
using MpIa.Api.Filters;
using MpIa.Api.Middlewares;
using MpIa.Domain.Interfaces;
using MpIa.Service.Extensions;

namespace MpIa.Api.Extensions;

public static class ApiServiceCollectionExtensions
{
    public static WebApplicationBuilder AddFarolMlApi(
        this WebApplicationBuilder builder)
    {
        builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false);
        builder.WebHost.UseSentry(o =>
        {
            o.Dsn = builder.Configuration["Sentry:Dsn"] ?? string.Empty;
            o.Environment = builder.Environment.EnvironmentName;
            o.SendDefaultPii = false;
            o.TracesSampleRate =
                builder.Environment.IsDevelopment() ? 1.0 : 0.1;
        });
        builder.Services.AddPublicEndpointHardening(builder.Configuration);
        builder.Services.AddControllersWithViews(o =>
            {
                o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
            })
            .AddJsonOptions(o =>
            {
                o.JsonSerializerOptions.PropertyNamingPolicy =
                    JsonNamingPolicy.SnakeCaseLower;
                o.JsonSerializerOptions.DictionaryKeyPolicy =
                    JsonNamingPolicy.SnakeCaseLower;
            });
        builder.Services.AddScoped<SeedOnlyFilter>();
        var dataProtection = builder.Services.AddDataProtection()
            .SetApplicationName("FarolML");
        var keysPath = builder.Configuration["DataProtection:KeysPath"];
        if (!string.IsNullOrWhiteSpace(keysPath))
            dataProtection.PersistKeysToFileSystem(
                new DirectoryInfo(keysPath));
        builder.Services.AddAntiforgery(o =>
        {
            o.HeaderName = "X-XSRF-TOKEN";
            o.Cookie.Name = "mpia-xsrf";
            o.Cookie.SameSite = SameSiteMode.Lax;
            o.Cookie.HttpOnly = true;
            o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        });
        var origins = builder.Configuration
            .GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:5173", "http://localhost:4173"];
        builder.Services.AddCors(o => o.AddPolicy("Front", p => p
            .WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()));
        if (string.Equals(builder.Configuration["Cache:Provider"],
                "Redis", StringComparison.OrdinalIgnoreCase))
        {
            builder.Services.AddStackExchangeRedisCache(o =>
            {
                o.Configuration =
                    builder.Configuration["Cache:Redis"] ?? "localhost:6379";
                o.InstanceName = "mpia:";
            });
        }
        else
        {
            builder.Services.AddDistributedMemoryCache();
        }
        builder.Services.AddFarolMlServices(builder.Configuration);
        builder.Services.AddFarolMlAuthentication(builder.Configuration);
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(o =>
        {
            o.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "MpIa.Api — Sistema de Anúncios",
                Version = "v1",
                Description = "Backend do painel de anúncios do Mercado " +
                    "Livre (.NET 10, DDD, Dapper + stored procedures). " +
                    "Autenticação: JWT do Keycloak (realm MP-IA). " +
                    "Escritas exigem o header X-XSRF-TOKEN de " +
                    "GET /api/v1/antiforgery/token.",
            });
            o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description =
                    "Token de acesso do Keycloak (mpia-front). Cole só o token.",
            });
            o.AddSecurityRequirement(document =>
                new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference("Bearer", document)] =
                        new List<string>(),
                });
        });
        return builder;
    }

    public static async Task InitializeDatabaseAsync(
        this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var bootstrap = scope.ServiceProvider
            .GetRequiredService<IDatabaseBootstrapService>();
        await bootstrap.ExecuteAsync();
    }
}
