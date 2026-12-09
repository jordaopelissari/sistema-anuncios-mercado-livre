using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using MpIa.Api;
using MpIa.Service;

// ─────────────────────────────────────────────────────────────────────────────
// MpIa.Api — o backend do painel de anúncios do Mercado Livre (.NET 10, DDD).
//
//   Front → controllers REST (/api/...) → serviços (MpIa.Service) →
//   repositórios Dapper (MpIa.Repository) → stored procedures (Postgres).
//   Nenhuma entidade trafega na API: tudo é DTO, via AutoMapper.
//   Login: Keycloak (realm MP-IA) — o front redireciona para a página do
//   Keycloak; aqui só validamos o JWT. O login próprio por hash existe
//   apenas como fallback dev DESLIGADO por padrão (Auth:LegacyLogin).
//   Antiforgery de verdade: GET /antiforgery/token + cookie, validado
//   em toda escrita (AutoValidateAntiforgeryToken).
// ─────────────────────────────────────────────────────────────────────────────

var builder = WebApplication.CreateBuilder(args);

// O AutoValidateAntiforgeryTokenAttribute precisa do filtro
// AutoValidateAntiforgeryTokenAuthorizationFilter, que o AddControllers()
// (API pura, sem Views) NÃO registra — toda chamada a um controller
// explodia com InvalidOperationException antes mesmo de executar o
// endpoint (visto em 2026-12-09 no GET /api/auth/me, que ia para 500).
// AddControllersWithViews registra o filtro e mantém o resto igual.
builder.Services.AddControllersWithViews(o =>
    {
        // Antiforgery em toda escrita (POST/PUT/PATCH/DELETE); GETs livres.
        // O login legado é a exceção ([IgnoreAntiforgeryToken] no controller).
        o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    })
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
        o.JsonSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseLower;
    });

// ── Antiforgery de verdade (nada de token fixo) ─────────────────────────────
// O front pede GET /antiforgery/token (o cookie revalidador vem junto),
// guarda o token SÓ em memória e manda no header X-XSRF-TOKEN em toda
// escrita, com credentials:include (o cookie precisa viajar junto).
builder.Services.AddAntiforgery(o =>
{
    o.HeaderName = "X-XSRF-TOKEN";
    o.Cookie.Name = "mpia-xsrf";
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.HttpOnly = true;
    o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});

// ── CORS: o front (localhost:5173) precisa mandar o cookie antiforgery ─────
var origens = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173", "http://localhost:4173"];
builder.Services.AddCors(o => o.AddPolicy("Front", p => p
    .WithOrigins(origens)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

// ── Cache: Redis (Cache:Provider = "Redis") ou memória ──────────────────────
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

// ── Serviços da aplicação ────────────────────────────────────────────────────
builder.Services.AddServices();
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
    // Microsoft.OpenApi 2.x (Swashbuckle 10): OpenApiReference saiu — a
    // referência ao esquema é OpenApiSecuritySchemeReference(document).
    o.AddSecurityRequirement(document =>
        new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] =
                new List<string>(),
        });
});

// ── Autenticação: UM esquema ("Bearer"), dois emissores ─────────────────────
// O esquema decide pelo `iss` do token: "mpia-dev" → chave local (login
// legado, desligado por padrão); qualquer outro → Keycloak (realm MP-IA).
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
            .ParametrosValidacaoDev();
    })
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme + "Kc", o =>
    {
        o.Authority = builder.Configuration["Auth:Keycloak:Authority"];
        o.Audience = builder.Configuration["Auth:Keycloak:Audience"];
        o.RequireHttpsMetadata = false; // Keycloak local (http) em dev
        // O token vem do navegador (localhost:8080), mas a API descobre
        // o Keycloak como keycloak:8080 — o `iss` do token não bate com o
        // padrão do JwtBearer, e TODO /api/* dá 401 — o front limpa a
        // sessão e volta para o login, mesmo com o Keycloak autenticando.
        // Por isso o issuer é aceito nas duas formas.
        // A audiência NÃO é validada: o client público mpia-front emite
        // o access token SEM nenhum claim `aud` (confirmado decodificando
        // o token no jwt.io) — nem o mapper de audience do realm garante
        // o claim — então qualquer lista de ValidAudiences falha com
        // IDX10214. A segurança continua pela assinatura, pelo emissor
        // e pelos papéis (realm_access.roles) do token.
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
    // Por padrão, toda rota /api/* exige autenticação (ver o filtro
    // abaixo). Auth:ExigirAutenticacao = false só para dev sem Keycloak.
    o.FallbackPolicy = builder.Configuration.GetValue("Auth:ExigirAutenticacao", true)
        ? new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser().Build()
        : null;
});

var app = builder.Build();

// ── Erros de regra (AppException) viram 400 com a mensagem ──────────────────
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

app.UseCors("Front");

app.UseSwagger();
app.UseSwaggerUI(o =>
{
    o.SwaggerEndpoint("/swagger/v1/swagger.json", "MpIa.Api v1");
    o.DocumentTitle = "MpIa.Api — Swagger";
});

app.MapGet("/", () => Results.Redirect("/swagger")).AllowAnonymous();

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

// ── Subida: schema + procedures + seed (idempotente) ────────────────────────
// Roda antes de qualquer endpoint: cria/atualiza as tabelas e rotinas e,
// se o banco estiver vazio (sem lojas), executa o seed com todos os dados
// de exemplo (340 anúncios, 3 lojas, usuários, fotos base64).
await MpIa.Api.DatabaseBootstrap.ExecutarAsync(app.Services, app.Logger);

// ── Antiforgery: token real + validação ─────────────────────────────────────
app.MapGet("/antiforgery/token", (IAntiforgery antiforgery, HttpContext http) =>
{
    var tokens = antiforgery.GetAndStoreTokens(http);
    return Results.Ok(new { token = tokens.RequestToken });
}).AllowAnonymous()
  .WithTags("Sistema").WithSummary("Token antiforgery real (header X-XSRF-TOKEN)");

app.MapPost("/antiforgery/validate", () => Results.Ok(new { ok = true }))
    .RequireAuthorization()
    // Não existe .ValidateAntiforgery() no ASP.NET Core — a forma de exigir
    // a validação num endpoint minimal é o metadado RequireAntiforgeryToken;
    // o app.UseAntiforgery() do pipeline faz a validação (400 sem token).
    .WithMetadata(new RequireAntiforgeryTokenAttribute())
    .WithTags("Sistema").WithSummary("Revalida o token antiforgery");

app.MapGet("/health", (CacheService cache) => Results.Ok(new
{
    ok = true,
    modo = "real",
    auth = "keycloak",
    cache = cache.RedisAtivo ? "redis" : "memory",
})).AllowAnonymous()
  .WithTags("Sistema").WithSummary("A API está no ar?");

app.MapControllers();

app.Run();
