using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using MpIa.Api;
using MpIa.Domain;
using MpIa.Service;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false);

builder.Services.AddPublicEndpointHardening(builder.Configuration);

builder.WebHost.UseSentry(o =>
{
    o.Dsn = builder.Configuration["Sentry:Dsn"] ?? string.Empty;
    o.Environment = builder.Environment.EnvironmentName;
    o.SendDefaultPii = false;
    o.TracesSampleRate = builder.Environment.IsDevelopment() ? 1.0 : 0.1;
});

builder.Services.AddControllersWithViews(o =>
    {

        o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    })
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
        o.JsonSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseLower;
    });

var dataProtection = builder.Services.AddDataProtection()
    .SetApplicationName("FarolML");
var keysPath = builder.Configuration["DataProtection:KeysPath"];
if (!string.IsNullOrWhiteSpace(keysPath))
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));

builder.Services.AddAntiforgery(o =>
{
    o.HeaderName = "X-XSRF-TOKEN";
    o.Cookie.Name = "mpia-xsrf";
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.HttpOnly = true;
    o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});

var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173", "http://localhost:4173"];
builder.Services.AddCors(o => o.AddPolicy("Front", p => p
    .WithOrigins(origins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

if (string.Equals(builder.Configuration["Cache:Provider"], "Redis",
        StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddStackExchangeRedisCache(o =>
    {
        o.Configuration = builder.Configuration["Cache:Redis"] ?? "localhost:6379";
        o.InstanceName = "mpia:";
    });
}
else
{
    builder.Services.AddDistributedMemoryCache();
}

builder.Services.AddServices(builder.Configuration);
builder.Services.AddHostedService<MpIa.Api.MercadoLivreSyncWorker>();
builder.Services.AddHttpClient("keycloak-admin");

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "MpIa.Api — Sistema de Anúncios",
        Version = "v1",
        Description = "Backend do painel de anúncios do Mercado Livre (.NET 10, DDD, " +
            "Dapper + stored procedures). Autenticação: JWT do Keycloak (realm MP-IA). " +
            "Escritas exigem o header X-XSRF-TOKEN de GET /antiforgery/token.",
    });
    o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Token de acesso do Keycloak (mpia-front). Cole só o token.",
    });

    o.AddSecurityRequirement(document =>
        new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] =
                new List<string>(),
        });
});

builder.Services.AddAuthentication("Bearer")
    .AddPolicyScheme("Bearer", "Bearer (Keycloak ou legado dev)", o =>
    {
        o.ForwardDefaultSelector = http =>
        {
            var token = http.Request.Headers.Authorization.ToString()
                .Replace("Bearer ", "", StringComparison.OrdinalIgnoreCase).Trim();
            try
            {
                var jwt = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler()
                    .ReadJwtToken(token);
                return jwt.Issuer == "mpia-dev"
                    ? JwtBearerDefaults.AuthenticationScheme + "Dev"
                    : JwtBearerDefaults.AuthenticationScheme + "Kc";
            }
            catch { return JwtBearerDefaults.AuthenticationScheme + "Dev"; }
        };
    })
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme + "Dev", o =>
    {
        o.TokenValidationParameters = new TokenService(builder.Configuration)
            .DevValidationParameters();
    })
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme + "Kc", o =>
    {
        o.Authority = builder.Configuration["Auth:Keycloak:Authority"];
        o.Audience = builder.Configuration["Auth:Keycloak:Audience"];
        o.RequireHttpsMetadata = false;

        var authority = builder.Configuration["Auth:Keycloak:Authority"]
            ?? "http://localhost:8080/realms/MP-IA";
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuers =
            [
                authority,
                authority.Replace("keycloak:8080", "localhost:8080"),
                authority.Replace("localhost:8080", "keycloak:8080"),
            ],
            ValidateAudience = false,
        };
    });
builder.Services.AddScoped<IClaimsTransformation, KeycloakClaimsTransformation>();
builder.Services.AddAuthorization(o =>
{

    o.FallbackPolicy = builder.Configuration.GetValue("Auth:RequireAuthentication",
            builder.Configuration.GetValue("Auth:ExigirAutenticacao", true))
        ? new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser().Build()
        : null;
});

var app = builder.Build();

app.Use(async (ctx, next) =>
{
    try
    {
        await next();
    }
    catch (AppException ex)
    {
        ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
        await ctx.Response.WriteAsJsonAsync(new { error = ex.Message });
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Falha não tratada em {Path}", ctx.Request.Path);
        ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await ctx.Response.WriteAsJsonAsync(new { error = "Algo deu errado ao processar a chamada." });
    }
});

if (builder.Configuration.GetValue("Security:TrustForwardedHeaders", false))
    app.UseForwardedHeaders();
app.UseSecurityHeaders();

app.UseCors("Front");
app.UseRateLimiter();

var exposeSwagger = app.Environment.IsDevelopment()
    || builder.Configuration.GetValue("Security:ExposeSwagger", false);
if (exposeSwagger)
{
    app.UseSwagger();
    app.UseSwaggerUI(o =>
    {
        o.SwaggerEndpoint("/swagger/v1/swagger.json", "MpIa.Api v1");
        o.DocumentTitle = "MpIa.Api — Swagger";
    });
    app.MapGet("/", () => Results.Redirect("/swagger")).AllowAnonymous();
}
else
{
    app.MapGet("/", () => Results.Ok(new { ok = true, service = "farolml-api" }))
        .AllowAnonymous();
}

app.UseAuthentication();
app.UseAuthorization();

app.Use(async (ctx, next) =>
{
    var isWrite = !HttpMethods.IsGet(ctx.Request.Method)
        && !HttpMethods.IsHead(ctx.Request.Method)
        && !HttpMethods.IsOptions(ctx.Request.Method)
        && !HttpMethods.IsTrace(ctx.Request.Method);
    var endpoint = ctx.GetEndpoint();
    var ignored = endpoint?.Metadata
        .GetMetadata<IgnoreAntiforgeryTokenAttribute>() is not null;
    if (isWrite && !ignored && endpoint is not null)
    {
        try
        {
            await ctx.RequestServices.GetRequiredService<IAntiforgery>()
                .ValidateRequestAsync(ctx);
        }
        catch (AntiforgeryValidationException ex)
        {
            app.Logger.LogWarning(
                "Antiforgery recusado em {Method} {Path}: {Reason}",
                ctx.Request.Method, ctx.Request.Path, ex.Message);
            ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
            await ctx.Response.WriteAsJsonAsync(new
            {
                error = "Token de segurança expirado ou inválido. " +
                        "Atualize a página e tente de novo.",
                code = "antiforgery_failed",
            });
            return;
        }
    }
    await next();
});
app.UseAntiforgery();

await MpIa.Api.DatabaseBootstrap.ExecuteAsync(app.Services, app.Logger);

app.MapGet("/antiforgery/token", (IAntiforgery antiforgery, HttpContext http) =>
{
    var tokens = antiforgery.GetAndStoreTokens(http);
    return Results.Ok(new { token = tokens.RequestToken });
}).AllowAnonymous()
  .RequireRateLimiting(SecurityHardening.PublicRead)
  .WithTags("Sistema").WithSummary("Token antiforgery real (header X-XSRF-TOKEN)");

app.MapPost("/antiforgery/validate", () => Results.Ok(new { ok = true }))
    .RequireAuthorization()

    .WithMetadata(new RequireAntiforgeryTokenAttribute())
    .WithTags("Sistema").WithSummary("Revalida o token antiforgery");

app.MapGet("/health", (CacheService cache) => Results.Ok(new
{
    ok = true,
    modo = "real",
    auth = "keycloak",
    cache = cache.IsRedisActive ? "redis" : "memory",
})).AllowAnonymous()
  .RequireRateLimiting(SecurityHardening.PublicRead)
  .WithTags("Sistema").WithSummary("A API está no ar?");

if (app.Environment.IsDevelopment())
{
    app.MapGet("/debug-sentry", () =>
    {
        throw new InvalidOperationException("FarolML backend Sentry test error");
    }).AllowAnonymous()
      .WithTags("Sistema").WithSummary("Dispara um erro de teste no Sentry (so Development)");
}

app.MapControllers();

app.Run();
