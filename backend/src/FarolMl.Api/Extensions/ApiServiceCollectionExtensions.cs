using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;
using FarolMl.Api.Filters;
using FarolMl.Api.Middlewares;
using FarolMl.Api.Responses;
using FarolMl.Domain.Interfaces;
using FarolMl.Service.ServiceExtensions;
using Sentry.Serilog;

namespace FarolMl.Api.Extensions;

public static class ApiServiceCollectionExtensions
{
    public static WebApplicationBuilder AddFarolMlApi(
        this WebApplicationBuilder builder)
    {
        builder.WebHost.ConfigureKestrel(o =>
        {
            o.AddServerHeader = false;
            o.Limits.MaxRequestBodySize = 5 * 1024 * 1024;
            o.Limits.MaxRequestLineSize = 8 * 1024;
            o.Limits.MaxRequestHeadersTotalSize = 32 * 1024;
        });
        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
        builder.Services.AddProblemDetails();
        builder.WebHost.UseSentry(o =>
        {
            o.Dsn = builder.Configuration["Sentry:Dsn"] ?? string.Empty;
            o.Environment = builder.Environment.EnvironmentName;
            o.SendDefaultPii = false;
            o.TracesSampleRate =
                builder.Environment.IsDevelopment() ? 1.0 : 0.1;
            o.SetBeforeSend(LogRedactor.ScrubEvent);
            o.SetBeforeBreadcrumb(LogRedactor.ScrubBreadcrumb);
            o.UseSerilog();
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
                o.JsonSerializerOptions.RespectNullableAnnotations = true;
            });
        builder.Services.Configure<ApiBehaviorOptions>(o =>
            o.InvalidModelStateResponseFactory = context =>
                new BadRequestObjectResult(ApiResult.Fail(
                    "invalid_request",
                    "Dados inválidos. Confira as informações " +
                    "e tente de novo.",
                    ApiEnvelopeMiddleware.CorrelationId(
                        context.HttpContext))));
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
            o.Cookie.SecurePolicy =
                AuthenticationExtensions.CookieSecure(builder.Configuration);
        });
        var origins = builder.Configuration
            .GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:5173", "http://localhost:4173"];
        builder.Services.AddCors(o => o.AddPolicy("Front", p => p
            .WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()));
        builder.Services.AddFarolMlAuthentication(
            builder.Configuration, builder.Environment);
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(o =>
        {
            o.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "FarolMl.Api — Sistema de Anúncios",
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

}
