using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;
using FarolMl.Api.Filters;
using FarolMl.Api.Middlewares;
using FarolMl.Api.Responses;
using FarolMl.Service.ServiceExtensions;
using FarolMl.Domain.Interfaces;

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
        builder.WebHost.UseSentry(
            (Sentry.AspNetCore.SentryAspNetCoreOptions o) =>
        {
            o.Dsn = builder.Configuration["Sentry:Dsn"] ?? string.Empty;
            o.Environment = builder.Environment.EnvironmentName;
            o.SendDefaultPii = false;
            o.TracesSampleRate =
                builder.Environment.IsDevelopment() ? 1.0 : 0.1;
            o.SetBeforeBreadcrumb(breadcrumb => new Sentry.Breadcrumb(
                breadcrumb.Message is { } message
                    ? LogRedactor.Redact(message)
                    : "",
                breadcrumb.Type ?? "",
                breadcrumb.Data?.ToDictionary(
                    pair => pair.Key,
                    pair => LogRedactor.Redact(pair.Value)),
                breadcrumb.Category,
                breadcrumb.Level));
            o.SetBeforeSend((sentryEvent, _) =>
            {
                if (sentryEvent.Message?.Formatted is { } formatted)
                    sentryEvent.Message.Formatted =
                        LogRedactor.Redact(formatted);
                foreach (var exception in
                    sentryEvent.SentryExceptions ?? [])
                    if (exception.Value is { } value)
                        exception.Value = LogRedactor.Redact(value);
                if (sentryEvent.Request is { } request)
                {
                    request.Url = LogRedactor.Redact(request.Url);
                    request.QueryString =
                        LogRedactor.Redact(request.QueryString);
                    request.Data = null;
                    request.Cookies = null;
                }
                return sentryEvent;
            });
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
        builder.Services.AddFarolMlAuthentication(builder.Configuration);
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
