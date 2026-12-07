using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using MpIa.Api.Common;
using MpIa.Api.Data;
using MpIa.Api.Domain;
using static MpIa.Api.Actions.Saida;

namespace MpIa.Api.Actions;

/// <summary>Usuários/liberações, solicitações de credencial e configurações.</summary>
public static class UsuariosEConfigActions
{
    private const int LimiteUsuariosPorLoja = 10;

    // ── liberações ───────────────────────────────────────────────────────────
    public static async Task<JsonNode> GetUserPermissions(ActionContext ctx, JsonElement a)
    {
        var lojaId = Args.Str(a, "storeId");
        var users = await ctx.Db.Liberacoes.Where(u => u.LojaId == lojaId)
            .OrderBy(u => u.Username).ToListAsync();
        return Obj(
            ("users", new JsonArray(users.Select(u => (JsonNode?)Liberacoes(u)).ToArray())),
            ("user_limit", LimiteUsuariosPorLoja), ("total_users", users.Count));
    }

    public static async Task<JsonNode> CreateUser(ActionContext ctx, JsonElement a)
    {
        var lojaId = Args.Str(a, "storeId");
        var username = Args.Str(a, "username").Trim().ToLowerInvariant();
        var email = Args.Str(a, "email").Trim();
        if (username.Length < 3) throw new AppException("O usuário precisa de pelo menos 3 caracteres.");
        if (!email.Contains('@')) throw new AppException("Digite um e-mail válido para o usuário.");
        if (await ctx.Db.Credenciais.AnyAsync(c => c.Username == username))
            throw new AppException("Esse usuário já existe.");
        if (await ctx.Db.Liberacoes.CountAsync(u => u.LojaId == lojaId) >= LimiteUsuariosPorLoja)
            throw new AppException("Limite de usuários da loja atingido.");

        var lib = new LiberacaoUsuario { LojaId = lojaId, Username = username, Email = email };
        LiberacoesService.DarPadraoNovo(lib);
        ctx.Db.Liberacoes.Add(lib);
        await ctx.Db.SaveChangesAsync();
        // A senha é GERADA (nunca digitada) e avisada uma única vez, na resposta.
        var senha = await ctx.GerarNovaSenhaAsync(username, lojaId, "comum");
        return Obj(("ok", true), ("username", username), ("senha_gerada", senha));
    }

    public static async Task<JsonNode> UpdateUserPermissions(ActionContext ctx, JsonElement a)
    {
        var lojaId = Args.Str(a, "storeId");
        var username = Args.Str(a, "username").Trim().ToLowerInvariant();
        var u = await ctx.Db.Liberacoes
            .FirstOrDefaultAsync(x => x.LojaId == lojaId && x.Username == username)
            ?? throw new AppException("Usuário não encontrado nesta loja.");

        void Aplica(string campo, Action<bool> set)
        {
            var v = Args.BoolOuNull(a, campo);
            if (v is not null) set(v.Value);
        }
        Aplica("createAds", v => u.CriarAnuncios = v);
        Aplica("publishAds", v => u.PublicarAnuncios = v);
        Aplica("changePrice", v => u.AlterarPreco = v);
        Aplica("editIdentity", v => u.EditarIdentidade = v);
        Aplica("editBanner", v => u.EditarBanner = v);
        Aplica("editMargin", v => u.EditarMargem = v);
        Aplica("editPhotoLimit", v => u.EditarLimiteFotos = v);
        Aplica("editAiThreshold", v => u.EditarIndiceIa = v);
        Aplica("validatePrice", v => u.ValidarPreco = v);
        Aplica("viewReports", v => u.VerRelatorios = v);
        u.AtualizadoEm = DateTime.UtcNow;

        // Cascata: se o SUPER USUÁRIO perdeu uma função, quem ele liberou
        // perde junto (ninguém segura uma liberação que o liberador não tem).
        var loja = await ctx.LojaAsync(lojaId);
        if (username == loja.SuperUsuarioUsername)
        {
            var outros = await ctx.Db.Liberacoes
                .Where(x => x.LojaId == lojaId && x.Username != username).ToListAsync();
            foreach (var o in outros)
            {
                o.CriarAnuncios &= u.CriarAnuncios;
                o.PublicarAnuncios &= u.PublicarAnuncios; o.AlterarPreco &= u.AlterarPreco;
                o.EditarIdentidade &= u.EditarIdentidade; o.EditarBanner &= u.EditarBanner;
                o.EditarMargem &= u.EditarMargem; o.EditarLimiteFotos &= u.EditarLimiteFotos;
                o.EditarIndiceIa &= u.EditarIndiceIa; o.ValidarPreco &= u.ValidarPreco;
                o.VerRelatorios &= u.VerRelatorios;
            }
        }
        await ctx.Db.SaveChangesAsync();
        return Obj(("ok", true));
    }

    // ── solicitações de credencial ───────────────────────────────────────────
    public static async Task<JsonNode> CreateCredentialRequest(ActionContext ctx, JsonElement a)
    {
        var req = new SolicitacaoCredencial
        {
            LojaId = Args.Str(a, "storeId"),
            Username = ctx.Username ?? "",
            Tipo = Args.Str(a, "kind"),
            NovoUsername = Args.StrOuNull(a, "newUsername"),
        };
        ctx.Db.Solicitacoes.Add(req);
        await ctx.Db.SaveChangesAsync();
        return Obj(("ok", true), ("id", req.Id));
    }

    public static async Task<JsonNode> ListCredentialRequests(ActionContext ctx, JsonElement _)
    {
        var reqs = await ctx.Db.Solicitacoes
            .OrderByDescending(r => r.CriadoEm).ToListAsync();
        return Obj(("requests", new JsonArray(reqs.Select(r => (JsonNode?)Obj(
            ("id", r.Id), ("store_id", r.LojaId), ("username", r.Username),
            ("kind", r.Tipo), ("new_username", N(r.NovoUsername)),
            ("status", r.Status), ("created_at", Iso(r.CriadoEm)))).ToArray())));
    }

    public static async Task<JsonNode> ResolveCredentialRequest(ActionContext ctx, JsonElement a)
    {
        var req = await ctx.Db.Solicitacoes.FindAsync(Args.IntOuNull(a, "id"))
            ?? throw new AppException("Solicitação não encontrada.");
        var aprovar = Args.BoolOuNull(a, "approve") ?? false;
        string? novaSenha = null;
        if (aprovar)
        {
            req.Status = "concluida";
            if (req.Tipo == "login" && !string.IsNullOrWhiteSpace(req.NovoUsername))
            {
                var cred = await ctx.Db.Credenciais
                    .FirstOrDefaultAsync(c => c.Username == req.Username);
                if (cred is not null) cred.Username = req.NovoUsername!;
                var lib = await ctx.Db.Liberacoes.FirstOrDefaultAsync(
                    u => u.LojaId == req.LojaId && u.Username == req.Username);
                if (lib is not null) lib.Username = req.NovoUsername!;
                req.Username = req.NovoUsername!;
            }
            // Aprovar troca o hash na hora e devolve a senha nova UMA vez.
            novaSenha = await ctx.GerarNovaSenhaAsync(req.Username, req.LojaId, "comum");
        }
        else req.Status = "recusada";
        await ctx.Db.SaveChangesAsync();
        return Obj(("ok", true), ("nova_senha", N(novaSenha)));
    }

    // ── configurações ────────────────────────────────────────────────────────
    public static async Task<JsonNode> GetSettings(ActionContext ctx, JsonElement a)
    {
        var cfg = await ctx.ConfiguracaoAsync();
        var loja = Args.Tem(a, "storeId") && !string.IsNullOrEmpty(Args.StrOuNull(a, "storeId"))
            ? await ctx.LojaAsync(Args.Str(a, "storeId")) : null;
        return Obj(("settings", Obj(
            ("cadastro_start_field", cfg.CampoInicialCadastro),
            ("appearance", cfg.Aparencia),
            ("ad_template", Obj(
                ("enabled", cfg.TemplateAtivo), ("html", cfg.TemplateHtml ?? ""),
                ("version", cfg.TemplateVersao))),
            ("sales_fee_percent", cfg.TaxaVendaPercent),
            ("photo_limit_per_ad", loja?.LimiteFotosPorAnuncio ?? 50),
            ("photo_limit_max", loja?.LimiteMaximoFotos ?? 50),
            ("ai_confidence_threshold", loja?.IndiceConfiancaIa ?? 0.65),
            ("pagination", Obj(
                ("page_size", cfg.ItensPorPagina),
                ("price_page_size", cfg.ItensPorPaginaPrecos),
                ("report_page_size", cfg.ItensPorPaginaRelatorios),
                ("republish_page_size", cfg.ItensPorPaginaRepublicacao))))));
    }

    public static async Task<JsonNode> UpdateSettings(ActionContext ctx, JsonElement a)
    {
        var cfg = await ctx.ConfiguracaoAsync();
        var templateMudou = false;

        if (Args.Tem(a, "cadastroStartField")) cfg.CampoInicialCadastro = Args.Str(a, "cadastroStartField");
        if (Args.Tem(a, "appearance")) cfg.Aparencia = Args.Str(a, "appearance");
        if (Args.Tem(a, "pageSize"))
        {
            var ps = Args.IntOuNull(a, "pageSize") ?? 10;
            if (ps is 10 or 20 or 50) cfg.ItensPorPagina = ps;
        }
        if (Args.Tem(a, "pricePageSize"))
        {
            var ps = Args.IntOuNull(a, "pricePageSize") ?? 10;
            if (ps is 5 or 10 or 15) cfg.ItensPorPaginaPrecos = ps;
        }
        if (Args.Tem(a, "reportPageSize"))
        {
            var ps = Args.IntOuNull(a, "reportPageSize") ?? 10;
            if (ps is 10 or 20 or 50) cfg.ItensPorPaginaRelatorios = ps;
        }
        if (Args.Tem(a, "republishPageSize"))
        {
            var ps = Args.IntOuNull(a, "republishPageSize") ?? 10;
            if (ps is 10 or 20 or 50) cfg.ItensPorPaginaRepublicacao = ps;
        }
        if (Args.Tem(a, "salesFeePercent")) cfg.TaxaVendaPercent = Args.DecOuNull(a, "salesFeePercent") ?? cfg.TaxaVendaPercent;

        // Identidade visual: quem valida se MUDOU é o backend. Mudou (HTML ou
        // o interruptor) → sobe a versão e a resposta avisa: os anúncios já
        // publicados ficam marcados como desatualizados (template_outdated).
        if (Args.Tem(a, "adTemplateEnabled"))
        {
            var novo = Args.BoolOuNull(a, "adTemplateEnabled") ?? cfg.TemplateAtivo;
            if (novo != cfg.TemplateAtivo) { cfg.TemplateAtivo = novo; templateMudou = true; }
        }
        if (Args.Tem(a, "adTemplateHtml"))
        {
            var novo = Args.StrOuNull(a, "adTemplateHtml");
            if (novo != cfg.TemplateHtml) { cfg.TemplateHtml = novo; templateMudou = true; }
        }
        if (templateMudou) cfg.TemplateVersao++;

        if (Args.Tem(a, "storeId") && !string.IsNullOrEmpty(Args.StrOuNull(a, "storeId")))
        {
            var loja = await ctx.LojaAsync(Args.Str(a, "storeId"));
            if (Args.Tem(a, "photoLimitPerAd"))
                loja.LimiteFotosPorAnuncio = Math.Min(
                    Args.IntOuNull(a, "photoLimitPerAd") ?? loja.LimiteFotosPorAnuncio,
                    loja.LimiteMaximoFotos);
            if (Args.Tem(a, "photoLimitMax")) loja.LimiteMaximoFotos = Args.IntOuNull(a, "photoLimitMax") ?? loja.LimiteMaximoFotos;
            if (Args.Tem(a, "aiConfidenceThreshold")) loja.IndiceConfiancaIa = Args.DoubleOuNull(a, "aiConfidenceThreshold") ?? loja.IndiceConfiancaIa;
        }
        cfg.AtualizadoEm = DateTime.UtcNow;
        await ctx.Db.SaveChangesAsync();
        return Obj(("ok", true), ("template_changed", templateMudou),
            ("template_version", cfg.TemplateVersao));
    }

    // ── integração (o interruptor do mock e os endpoints) ────────────────────
    public static async Task<JsonNode> GetIntegration(ActionContext ctx, JsonElement _)
    {
        var cfg = await ctx.ConfiguracaoAsync();
        var mockEndpoint = cfg.MockEndpoint ?? "http://localhost:5080";
        return Obj(
            ("mock_enabled", cfg.MockAtivo), ("api_endpoint", N(cfg.ApiEndpoint)),
            ("mock_endpoint", mockEndpoint),
            ("base_url", cfg.MockAtivo ? mockEndpoint : cfg.ApiEndpoint));
    }

    public static async Task<JsonNode> UpdateIntegration(ActionContext ctx, JsonElement a)
    {
        var cfg = await ctx.ConfiguracaoAsync();
        if (Args.Tem(a, "mockEnabled")) cfg.MockAtivo = Args.BoolOuNull(a, "mockEnabled") ?? cfg.MockAtivo;
        if (Args.Tem(a, "apiEndpoint")) cfg.ApiEndpoint = Args.StrOuNull(a, "apiEndpoint");
        if (Args.Tem(a, "mockEndpoint")) cfg.MockEndpoint = Args.StrOuNull(a, "mockEndpoint");
        await ctx.Db.SaveChangesAsync();
        return await GetIntegration(ctx, a);
    }

    public static Task<JsonNode> IntegrationHandshake(ActionContext ctx, JsonElement _)
    {
        var modo = "mock"; // este backend é o destino "real" do front; o ML/IA são mocks internos
        JsonNode passo(string key, string label, string status, string detail) =>
            Obj(("key", key), ("label", label), ("status", status), ("detail", detail));
        return Task.FromResult<JsonNode>(Obj(
            ("mode", modo),
            ("steps", new JsonArray(
                passo("banco", "PostgreSQL conectado", "ok", "EF Core + Npgsql"),
                passo("auth", "Autenticação", "ok", "Bearer JWT (sessão) ou Keycloak realm MP-IA"),
                passo("antiforgery", "Antiforgery", "ok", "Token fixo em GET /antiforgery/token (pode ser desabilitado)"),
                passo("mercado_livre", "Mercado Livre", "mock", "Publicação e comparáveis simulados no backend"),
                passo("ia", "IA de catalogação", "mock", "Identificação simulada pela base de consulta")))));
    }

    // ── documento do mock (exportar/importar o estado em JSON) ───────────────
    public static async Task<JsonNode> GetMockDocument(ActionContext ctx, JsonElement _)
    {
        var json = await MockJsonExporter.ExportarAsync(ctx.Db);
        var contagens = await Contagens(ctx);
        return Obj(("json", json), ("atualizado_em", Iso(DateTime.UtcNow)),
            ("tamanho_bytes", System.Text.Encoding.UTF8.GetByteCount(json)),
            ("base_url_mock", "http://localhost:5080"), ("contagens", contagens));
    }

    public static async Task<JsonNode> ImportMockDocument(ActionContext ctx, JsonElement a)
    {
        await MockJsonImporter.ImportarAsync(ctx.Db, Args.Str(a, "json"));
        return Obj(("ok", true), ("contagens", await Contagens(ctx)));
    }

    private static async Task<JsonObject> Contagens(ActionContext ctx) => Obj(
        ("lojas", await ctx.Db.Lojas.CountAsync()),
        ("usuarios", await ctx.Db.Liberacoes.CountAsync()),
        ("credenciais", await ctx.Db.Credenciais.CountAsync()),
        ("anuncios", await ctx.Db.Anuncios.CountAsync()),
        ("solicitacoes", await ctx.Db.Solicitacoes.CountAsync()),
        ("catalogos", await ctx.Db.CatalogoConsulta.CountAsync()),
        ("imagens_base64", await ctx.Db.Arquivos.CountAsync()));
}
