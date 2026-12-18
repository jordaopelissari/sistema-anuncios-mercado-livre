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

// ─────────────────────────────────────────────────────────────────────────────
// MpIa.Api — the Mercado Livre ads panel backend (.NET 10, DDD).
//
//   Front → REST controllers (/api/...) → services (MpIa.Service) →
//   Dapper repositories (MpIa.Repository) → stored procedures (Postgres).
//   No entity crosses the API: everything is a DTO, via AutoMapper.
//   Login: Keycloak (realm MP-IA) — the front redirects to the Keycloak
//   page; here we only validate the JWT. The hash-based login exists
//   only as a dev fallback, OFF by default (Auth:LegacyLogin).
//   Real antiforgery: GET /antiforgery/token + cookie, validated on
//   every write (AutoValidateAntiforgeryToken).
// ─────────────────────────────────────────────────────────────────────────────

var builder = WebApplication.CreateBuilder(args);

// No "Server: Kestrel" banner — one less fingerprint for scanners.
builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false);

// Public-surface hardening: per-IP rate limits on the anonymous
// endpoints + forwarded-header trust behind the Cloudflare Tunnel
// (both configured under "Security"; see SecurityHardening).
builder.Services.AddPublicEndpointHardening(builder.Configuration);

// ── Sentry (projeto farolml-backend): erros + tracing ───────────────────────
// DSN vem da secao Sentry do appsettings ou da variavel Sentry__Dsn
// (vazia = desligado). Sem PII padrao. Sample rate: dev 1.0 para
// validar, producao 0.1. Token de autenticacao nunca entra no codigo.
builder.WebHost.UseSentry(o =>
{
    o.Dsn = builder.Configuration["Sentry:Dsn"] ?? string.Empty;
    o.Environment = builder.Environment.EnvironmentName;
    o.SendDefaultPii = false;
    o.TracesSampleRate = builder.Environment.IsDevelopment() ? 1.0 : 0.1;
});

// The AutoValidateAntiforgeryTokenAttribute needs the
// AutoValidateAntiforgeryTokenAuthorizationFilter, which AddControllers()
// (pure API, no Views) does NOT register — every controller call blew up
// with InvalidOperationException before even running the endpoint (seen
// on 2026-12-09 in GET /api/auth/me, which went 500).
// AddControllersWithViews registers the filter and keeps the rest equal.
builder.Services.AddControllersWithViews(o =>
    {
        // Antiforgery on every write (POST/PUT/PATCH/DELETE); GETs are free.
        // The legacy login is the exception ([IgnoreAntiforgeryToken] on the controller).
        o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    })
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
        o.JsonSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseLower;
    });

// ── Data Protection keys: they sign/encrypt the antiforgery tokens ────────
// Without a persisted key ring, every new container generates fresh keys
// and every antiforgery cookie/token issued before the deploy becomes
// undecryptable — writes from an already-open SPA then fail with a mute
// 400 until a full reload (seen in production on 2026-12-18, right after
// a sequence of deploys). Production sets DataProtection:KeysPath to a
// Docker volume (docker-compose.prod.yml) so the ring survives deploys;
// dev keeps the default per-user folder. The application name is pinned
// so the ring identity does not depend on the content-root path.
var dataProtection = builder.Services.AddDataProtection()
    .SetApplicationName("FarolML");
var keysPath = builder.Configuration["DataProtection:KeysPath"];
if (!string.IsNullOrWhiteSpace(keysPath))
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));

// ── Real antiforgery (no fixed token) ───────────────────────────────────────
// The front asks GET /antiforgery/token (the revalidator cookie comes
// along), keeps the token ONLY in memory and sends it in the X-XSRF-TOKEN
// header on every write, with credentials:include (the cookie must travel).
builder.Services.AddAntiforgery(o =>
{
    o.HeaderName = "X-XSRF-TOKEN";
    o.Cookie.Name = "mpia-xsrf";
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.HttpOnly = true;
    o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});

// ── CORS: the front (localhost:5173) must send the antiforgery cookie ──────
var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173", "http://localhost:4173"];
builder.Services.AddCors(o => o.AddPolicy("Front", p => p
    .WithOrigins(origins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

// ── Cache: Redis (Cache:Provider = "Redis") or memory ───────────────────────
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

// ── Application services ────────────────────────────────────────────────────
builder.Services.AddServices(builder.Configuration);
builder.Services.AddHostedService<MpIa.Api.MercadoLivreSyncWorker>();
builder.Services.AddHttpClient("keycloak-admin");

// ── Swagger/OpenAPI ──────────────────────────────────────────────────────────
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
    // Microsoft.OpenApi 3.x (Swashbuckle 11): OpenApiReference is gone — the
    // reference to the scheme is OpenApiSecuritySchemeReference(document).
    o.AddSecurityRequirement(document =>
        new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] =
                new List<string>(),
        });
});

// ── Authentication: ONE scheme ("Bearer"), two issuers ──────────────────────
// The scheme decides by the token's `iss`: "mpia-dev" → local key (legacy
// login, off by default); anything else → Keycloak (realm MP-IA).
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
        o.RequireHttpsMetadata = false; // local Keycloak (http) in dev
        // The token comes from the browser (localhost:8080), but the API
        // discovers Keycloak as keycloak:8080 — the token's `iss` does not
        // match JwtBearer's default, and every /api/* returns 401 — the
        // front clears the session and goes back to login, even with
        // Keycloak authenticating. That is why the issuer is accepted in
        // both forms.
        // The audience is NOT validated: the public client mpia-front
        // issues the access token with NO `aud` claim at all (confirmed by
        // decoding the token on jwt.io) — not even the realm's audience
        // mapper guarantees the claim — so any ValidAudiences list fails
        // with IDX10214. Security still rests on the signature, the issuer
        // and the token's roles (realm_access.roles).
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
    // By default, every /api/* route requires authentication (see the
    // filter below). Auth:ExigirAutenticacao = false is only for dev
    // without Keycloak.
    o.FallbackPolicy = builder.Configuration.GetValue("Auth:ExigirAutenticacao", true)
        ? new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser().Build()
        : null;
});

var app = builder.Build();

// ── Rule errors (AppException) become 400 with the message ──────────────────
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

// Forwarded headers first (only when trusted by configuration), so
// IsHttps/client IP reflect the public hop through the tunnel.
if (builder.Configuration.GetValue("Security:TrustForwardedHeaders", false))
    app.UseForwardedHeaders();
app.UseSecurityHeaders();

app.UseCors("Front");
app.UseRateLimiter();

// Swagger is a dev tool: in production it stays off unless
// Security:ExposeSwagger=true is set on purpose (it maps the whole
// API surface for anyone who finds it).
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

// Antiforgery failure must not be a mute 400: the framework middleware
// answers a bare problem+json ("Bad Request", no detail), which cost a
// production diagnosis on 2026-12-18. This pre-validation runs the same
// check first and, on failure, logs the reason (never the token) and
// answers with a stable code the front recognizes to refetch the token
// and retry the write once. Endpoints marked [IgnoreAntiforgeryToken]
// (legacy login, ML webhook) are skipped exactly as the framework does.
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

// ── Startup: schema + procedures + seed (idempotent) ────────────────────────
// Runs before any endpoint: creates/updates the tables and routines and,
// if the database is empty (no companies), runs the seed with all the
// example data (340 ads, 3 companies, users, base64 photos).
await MpIa.Api.DatabaseBootstrap.ExecuteAsync(app.Services, app.Logger);

// ── Antiforgery: real token + validation ────────────────────────────────────
app.MapGet("/antiforgery/token", (IAntiforgery antiforgery, HttpContext http) =>
{
    var tokens = antiforgery.GetAndStoreTokens(http);
    return Results.Ok(new { token = tokens.RequestToken });
}).AllowAnonymous()
  .RequireRateLimiting(SecurityHardening.PublicRead)
  .WithTags("Sistema").WithSummary("Token antiforgery real (header X-XSRF-TOKEN)");

app.MapPost("/antiforgery/validate", () => Results.Ok(new { ok = true }))
    .RequireAuthorization()
    // There is no .ValidateAntiforgery() in ASP.NET Core — the way to
    // demand validation on a minimal endpoint is the RequireAntiforgeryToken
    // metadata; the app.UseAntiforgery() in the pipeline does the
    // validation (400 without a token).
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

// Gatilho manual de teste do Sentry, so em Development:
// GET /debug-sentry dispara um erro para conferir a chegada no Sentry.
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
