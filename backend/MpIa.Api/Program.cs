// ─────────────────────────────────────────────────────────────────────────────
// MpIa.Api — o backend do painel de anúncios do Mercado Livre.
//
// O front fala UM protocolo só, o mesmo do mock:
//     POST /actions            { "action": "listAds", "args": { ... } }
//     Authorization: Bearer <token da sessão>
//     X-XSRF-TOKEN: <antiforgery>   (opcional — ver /antiforgery/token)
// Trocar mock ↔ backend real é só trocar a base URL no front
// (VITE_API_BASE_URL). Este projeto É o backend real: PostgreSQL via
// EF Core, validações todas aqui (o front é um ambiente inseguro).
//
// Autenticação (configuração Auth:Mode):
//   "Dev"      → a action `login` confere a senha contra o hash no banco e
//                emite um JWT assinado com Auth:DevSigningKey.
//   "Keycloak" → quem emite o token é o Keycloak (realm MP-IA); aqui só
//                validamos (o front passa a buscar o token direto no
//                Keycloak). A action `login` local continua respondendo
//                para desenvolvimento, com as credenciais do banco.
// ─────────────────────────────────────────────────────────────────────────────

using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using MpIa.Api.Actions;
using MpIa.Api.Common;
using MpIa.Api.Data;
using MpIa.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// Utilitário: `dotnet run -- --schema-sql` imprime o DDL do PostgreSQL
// gerado DESTE modelo (é assim que database/schema.sql é regenerado).
if (args.Contains("--schema-sql"))
{
    var opts = new DbContextOptionsBuilder<AppDbContext>()
        .UseNpgsql("Host=localhost;Database=mpia").Options;
    using var ctxSql = new AppDbContext(opts);
    Console.WriteLine(ctxSql.Database.GenerateCreateScript());
    return;
}

// ── Banco: PostgreSQL (produção/Docker) ou SQLite (teste local sem Docker) ──
var provider = builder.Configuration["Database:Provider"] ?? "Postgres";
builder.Services.AddDbContext<AppDbContext>(opt =>
{
    if (provider == "Sqlite")
        opt.UseSqlite(builder.Configuration.GetConnectionString("Sqlite"));
    else
        opt.UseNpgsql(builder.Configuration.GetConnectionString("Postgres"));
    // Nomes snake_case: convenção aplicada no OnModelCreating do contexto.
});

// ── Serviços ─────────────────────────────────────────────────────────────────
builder.Services.AddSingleton<TokenService>();
builder.Services.AddScoped<IMercadoLivreService, MercadoLivreMockService>();
builder.Services.AddScoped<IIaCatalogacaoService, IaCatalogacaoMockService>();
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

// ── Swagger/OpenAPI ──────────────────────────────────────────────────────────
// Documentação interativa em /swagger (e o JSON em /swagger/v1/swagger.json).
// Fica ligado em QUALQUER ambiente — inclusive no Docker, onde a API roda
// como Production — porque é a ferramenta de teste do protocolo /actions.
// O botão "Authorize" aceita o Bearer devolvido pela action `login`.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "MpIa.Api — Sistema de Anúncios",
        Version = "v1",
        Description = "Backend do painel de anúncios do Mercado Livre. " +
            "O front fala um protocolo só: POST /actions com " +
            "{ \"action\": \"listAds\", \"args\": { ... } }, o Bearer da " +
            "sessão (action `login`) e o X-XSRF-TOKEN de /antiforgery/token.",
    });
    o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Token da sessão: rode a action `login` em POST /actions " +
            "e cole aqui só o token (sem a palavra Bearer).",
    });
    o.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme, Id = "Bearer",
                },
            },
            Array.Empty<string>()
        },
    });
});

// ── Autenticação: dois emissores possíveis, UM esquema ("Bearer") ────────────
// O esquema decide pelo `iss` do token: "mpia-dev" → chave local;
// qualquer outro → autoridade do Keycloak (descoberta OIDC do realm MP-IA).
var authMode = builder.Configuration["Auth:Mode"] ?? "Dev";
builder.Services.AddAuthentication("Bearer")
    .AddPolicyScheme("Bearer", "Bearer (dev ou Keycloak)", o =>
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
        // Os parâmetros vêm do TokenService (mesma chave que emite).
        o.TokenValidationParameters = new TokenService(builder.Configuration)
            .ParametrosValidacaoDev();
    })
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme + "Kc", o =>
    {
        o.Authority = builder.Configuration["Auth:Keycloak:Authority"];
        o.Audience = builder.Configuration["Auth:Keycloak:Audience"];
        o.RequireHttpsMetadata = false; // Keycloak local (http) em dev
    });
builder.Services.AddAuthorization();

var app = builder.Build();
app.UseCors();

// Swagger ANTES da autenticação: a documentação é pública de propósito
// (é ferramenta de desenvolvimento/teste do protocolo).
app.UseSwagger();
app.UseSwaggerUI(o =>
{
    o.SwaggerEndpoint("/swagger/v1/swagger.json", "MpIa.Api v1");
    o.DocumentTitle = "MpIa.Api — Swagger";
});

// A raiz da API leva direto para o Swagger (não há página inicial própria).
app.MapGet("/", () => Results.Redirect("/swagger"));

app.UseAuthentication();
app.UseAuthorization();

// ── Subida: cria o banco, atualiza o schema e importa o mock.json ───────────
// O banco do Docker (volume pgdata) sobrevive entre versões: o seed.sql só
// roda no PRIMEIRO up com o volume vazio, e o EnsureCreatedAsync() NÃO
// adiciona colunas em tabelas que já existem. Sem o upgrade abaixo, um
// volume criado por uma versão antiga quebra a versão nova: a etapa 19
// adicionou a coluna configuracoes.itens_por_pagina_precos, e o listAds
// (que lê a configuração antes de listar) caía com "column does not
// exist" — a API ficava no ar (Swagger abria, login funcionava) mas
// nenhum anúncio carregava. A etapa 22 adicionou mais duas colunas —
// configuracoes.itens_por_pagina_relatorios e
// liberacoes_usuario.ver_relatorios — com o mesmo risco, e o mesmo
// upgrade as cobre. A etapa 30 adicionou outras duas —
// configuracoes.itens_por_pagina_republicacao (o tamanho da fila de
// republicação) e anuncios.template_republicado_em (o registro da
// republicação) — e o upgrade as cobre também. Por isso a subida faz
// o upgrade do schema aqui, idempotente (ADD COLUMN IF NOT EXISTS),
// sem apagar nenhum dado.
// A subida também espera o Postgres ficar pronto: a API pode subir antes
// dele, e sem o retry ela caía na subida e não voltava sozinha.
using (var escopo = app.Services.CreateScope())
{
    var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
    var pronto = false;
    for (var tentativa = 1; tentativa <= 10 && !pronto; tentativa++)
    {
        try
        {
            await db.Database.EnsureCreatedAsync();
            pronto = true;
        }
        catch (Exception ex)
        {
            app.Logger.LogWarning(ex,
                "Banco ainda não pronto (tentativa {Tentativa}/10). Tentando de novo em 3s.",
                tentativa);
            if (tentativa < 10)
                await Task.Delay(TimeSpan.FromSeconds(3));
        }
    }
    if (!pronto)
        throw new InvalidOperationException(
            "Não foi possível conectar ao banco após 10 tentativas.");
    // Upgrade de schema para volumes criados por versões antigas.
    // Postgres: ADD COLUMN IF NOT EXISTS é idempotente. No SQLite (dev
    // local no VS) o EnsureCreated já cria as tabelas a partir do modelo,
    // então o upgrade só roda no Postgres.
    if (db.Database.IsNpgsql())
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "ALTER TABLE configuracoes " +
                "ADD COLUMN IF NOT EXISTS itens_por_pagina_precos integer NOT NULL DEFAULT 10;");
            await db.Database.ExecuteSqlRawAsync(
                "ALTER TABLE configuracoes " +
                "ADD COLUMN IF NOT EXISTS itens_por_pagina_relatorios integer NOT NULL DEFAULT 10;");
            await db.Database.ExecuteSqlRawAsync(
                "ALTER TABLE configuracoes " +
                "ADD COLUMN IF NOT EXISTS itens_por_pagina_republicacao integer NOT NULL DEFAULT 10;");
            await db.Database.ExecuteSqlRawAsync(
                "ALTER TABLE anuncios " +
                "ADD COLUMN IF NOT EXISTS template_republicado_em timestamp with time zone;");
            await db.Database.ExecuteSqlRawAsync(
                "ALTER TABLE liberacoes_usuario " +
                "ADD COLUMN IF NOT EXISTS ver_relatorios boolean NOT NULL DEFAULT false;");
            app.Logger.LogInformation("Schema do banco atualizado (colunas que faltavam foram criadas).");
        }
        catch (Exception ex)
        {
            // O upgrade nunca pode derrubar a subida: registra e segue —
            // o pior caso é o erro original aparecer de novo no log.
            app.Logger.LogWarning(ex, "Não foi possível atualizar o schema do banco.");
        }
    }
    if (!await db.Lojas.AnyAsync())
    {
        var caminho = builder.Configuration["Database:MockJsonPath"] ?? "data/mock.json";
        var arquivo = File.Exists(caminho) ? caminho
            : Path.Combine(AppContext.BaseDirectory, "mock.json");
        if (File.Exists(arquivo))
        {
            await MockJsonImporter.ImportarAsync(db, await File.ReadAllTextAsync(arquivo));
            app.Logger.LogInformation("Banco semeado a partir de {Arquivo}.", arquivo);
        }
    }
}

// ── Antiforgery: token fixo (ou desabilitado) ────────────────────────────────
// O front pede uma vez, guarda SÓ em memória e manda no X-XSRF-TOKEN.
// Token fixo é aceito; vazio no appsettings = endpoint 404 = desabilitado.
app.MapGet("/antiforgery/token", (IConfiguration config) =>
{
    var token = config["Antiforgery:TokenFixo"];
    return string.IsNullOrEmpty(token)
        ? Results.NotFound(new { error = "Antiforgery desabilitado neste backend." })
        : Results.Ok(new { token });
}).WithTags("Sistema").WithSummary("Token antiforgery fixo (X-XSRF-TOKEN)");

app.MapGet("/health", () => Results.Ok(new { ok = true, modo = authMode }))
    .WithTags("Sistema").WithSummary("A API está no ar?");

// ── Arquivos que o BACKEND envia (logo do banner). O front nunca grava. ─────
app.MapGet("/arquivos/{**key}", async (string key, AppDbContext db) =>
{
    var arq = await db.Arquivos.FindAsync(key);
    if (arq is null) return Results.NotFound();
    var bytes = Convert.FromBase64String(arq.ConteudoBase64);
    return Results.File(bytes, arq.MimeType);
}).WithTags("Arquivos").WithSummary("Arquivo servido pelo backend (ex.: logo do banner)");

// ── IA de catalogação (mock) — endpoint extra, fora do protocolo de actions ──
app.MapPost("/api/ia/identificar", async (JsonElement corpo, IIaCatalogacaoService ia) =>
{
    var fotoKey = corpo.TryGetProperty("fotoKey", out var f) ? f.GetString() : null;
    var sku = corpo.TryGetProperty("sku", out var s) ? s.GetString() : null;
    var r = await ia.IdentificarAsync(fotoKey, sku);
    return Results.Ok(new
    {
        titulo = r.Titulo, confianca = r.Confianca,
        precisa_segunda_opiniao = r.PrecisaSegundaOpiniao,
        part_number = r.PartNumber, oem = r.Oem, observacao = r.Observacao,
    });
}).WithTags("IA").WithSummary("Identificação por foto/SKU (mock, atrás de IIaCatalogacaoService)");

// ── O protocolo de actions ───────────────────────────────────────────────────
app.MapPost("/actions", async (HttpContext http, JsonElement corpo,
    AppDbContext db, IConfiguration config, TokenService tokens,
    IMercadoLivreService ml, IIaCatalogacaoService ia) =>
{
    var nome = corpo.TryGetProperty("action", out var ac) ? ac.GetString() : null;
    if (nome is null || !Dispatcher.Todas.TryGetValue(nome, out var handler))
        return Results.NotFound(new { error = $"Action '{nome}' não existe." });

    // Quem está chamando: valida o Bearer quando ele vem. Sem token, só
    // passa se Auth:ExigirAutenticacao = false (compatibilidade do MVP) —
    // a action `login` é sempre aberta.
    string? username = null, papel = null;
    var autenticado = http.User.Identity?.IsAuthenticated == true;
    if (autenticado)
    {
        username = http.User.FindFirst("preferred_username")?.Value
            ?? http.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        papel = http.User.FindFirst("papel")?.Value
            ?? (http.User.IsInRole("admin") ? "admin" : "comum");
    }
    var exigir = config.GetValue("Auth:ExigirAutenticacao", false);
    if (exigir && nome != "login" && !autenticado)
        return Results.Unauthorized();

    var args = corpo.TryGetProperty("args", out var ar) ? ar : default;
    var ctx = new ActionContext(db, config, tokens, ml, ia, username, papel);
    try
    {
        JsonNode resultado = await handler(ctx, args);
        return Results.Content(resultado.ToJsonString(), "application/json");
    }
    catch (AppException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Falha na action {Action}", nome);
        return Results.BadRequest(new { error = "Algo deu errado ao processar a chamada." });
    }
}).WithTags("Actions — protocolo do front")
  .WithSummary("POST único do front: { action, args } — as 31 actions passam por aqui");

app.Run();
