using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using MpIa.Api.Common;
using MpIa.Api.Domain;
using MpIa.Api.Services;
using static MpIa.Api.Actions.Saida;

namespace MpIa.Api.Actions;

/// <summary>Login e as actions de lojas/banner (admin da plataforma e super usuário).</summary>
public static class AuthELojasActions
{
    // ── login ────────────────────────────────────────────────────────────────
    // A senha é conferida no SERVIDOR contra o hash da credencial DAQUELE
    // usuário. O front nunca tem senha nenhuma. Sucesso devolve o token da
    // sessão (JWT) que vai como Bearer nas próximas chamadas.
    public static async Task<JsonNode> Login(ActionContext ctx, JsonElement a)
    {
        var username = Args.Str(a, "username").Trim().ToLowerInvariant();
        var senha = Args.Str(a, "password");
        var negado = Obj(("ok", false), ("username", null), ("role", null), ("token", null));

        var cred = await ctx.Db.Credenciais.FirstOrDefaultAsync(c => c.Username == username);
        if (cred is null || !SenhaService.Confere(senha, cred.SenhaHash)) return negado;

        return Obj(
            ("ok", true), ("username", username), ("role", cred.Papel),
            ("token", ctx.Tokens.Emitir(username, cred.Papel)));
    }

    // ── getStores ────────────────────────────────────────────────────────────
    public static async Task<JsonNode> GetStores(ActionContext ctx, JsonElement _)
    {
        var lojas = await ctx.Db.Lojas.OrderBy(l => l.Id).ToListAsync();
        var arr = new JsonArray();
        foreach (var l in lojas)
        {
            var membros = await ctx.Db.Liberacoes
                .Where(u => u.LojaId == l.Id).Select(u => u.Username).ToListAsync();
            arr.Add(Obj(
                ("id", l.Id), ("name", l.Nome), ("tagline", l.Tagline),
                ("theme", l.Tema), ("logo", l.Logo),
                ("custom_logo_url", l.LogoPersonalizadoKey is null
                    ? null : $"/arquivos/{l.LogoPersonalizadoKey}"),
                ("manager_username", l.SuperUsuarioUsername),
                ("manager_email", N(l.SuperUsuarioEmail)),
                ("manager_disabled", l.SuperUsuarioDesativado),
                ("active", l.Ativa), ("inactive_reason", N(l.MotivoInativa)),
                ("members", new JsonArray(membros.Select(m => (JsonNode?)JsonValue.Create(m)).ToArray())),
                ("user_count", membros.Count), ("user_limit", 10)));
        }
        return Obj(("stores", arr));
    }

    // ── banner ───────────────────────────────────────────────────────────────
    public static async Task<JsonNode> GetBanner(ActionContext ctx, JsonElement a)
    {
        var l = await ctx.LojaAsync(Args.Str(a, "storeId"));
        return Obj(("banner", Obj(
            ("store_id", l.Id), ("store_name", l.Nome), ("tagline", l.Tagline),
            ("theme", l.Tema), ("logo", l.Logo),
            ("custom_logo_url", l.LogoPersonalizadoKey is null
                ? null : $"/arquivos/{l.LogoPersonalizadoKey}"))));
    }

    public static async Task<JsonNode> UpdateBanner(ActionContext ctx, JsonElement a)
    {
        var l = await ctx.LojaAsync(Args.Str(a, "storeId"));
        l.Nome = Args.Str(a, "storeName");
        l.Tagline = Args.Str(a, "tagline", obrigatorio: false);
        l.Tema = Args.Str(a, "theme");
        l.Logo = Args.Str(a, "logo");
        l.AtualizadoEm = DateTime.UtcNow;
        await ctx.Db.SaveChangesAsync();
        return Obj(("ok", true));
    }

    // O front MANDA o arquivo para o backend validar; quem devolve a imagem
    // ao site é o backend (GET /arquivos/...). O front nunca grava arquivo.
    public static async Task<JsonNode> UploadBannerLogo(ActionContext ctx, JsonElement a)
    {
        var l = await ctx.LojaAsync(Args.Str(a, "storeId"));
        var base64 = Args.Str(a, "dataBase64");
        var mime = Args.Str(a, "mimeType");
        if (!mime.StartsWith("image/"))
            throw new AppException("O logo precisa ser uma imagem.");
        _ = Convert.FromBase64String(base64); // valida o conteúdo
        var key = $"logos/{l.Id}";
        var arq = await ctx.Db.Arquivos.FindAsync(key);
        if (arq is null) { arq = new Arquivo { Key = key }; ctx.Db.Arquivos.Add(arq); }
        arq.MimeType = mime;
        arq.ConteudoBase64 = base64;
        arq.AtualizadoEm = DateTime.UtcNow;
        l.Logo = "personalizado";
        l.LogoPersonalizadoKey = key;
        await ctx.Db.SaveChangesAsync();
        return Obj(("ok", true));
    }

    // ── super usuário da loja (admin cadastra/troca; nunca busca) ────────────
    public static async Task<JsonNode> SaveStoreManager(ActionContext ctx, JsonElement a)
    {
        var l = await ctx.LojaAsync(Args.Str(a, "storeId"));
        var username = Args.Str(a, "username").Trim().ToLowerInvariant();
        var email = Args.Str(a, "email").Trim();
        if (!email.Contains('@')) throw new AppException("Digite um e-mail válido para o super usuário.");
        var jaEra = l.SuperUsuarioUsername == username && l.SuperUsuarioEmail is not null;
        l.SuperUsuarioUsername = username;
        l.SuperUsuarioEmail = email;
        l.SuperUsuarioDesativado = false;
        await ctx.Db.SaveChangesAsync();

        // O super usuário ganha a linha de liberações (tudo) e a credencial.
        var lib = await ctx.Db.Liberacoes
            .FirstOrDefaultAsync(u => u.LojaId == l.Id && u.Username == username);
        if (lib is null)
        {
            lib = new LiberacaoUsuario { LojaId = l.Id, Username = username };
            ctx.Db.Liberacoes.Add(lib);
        }
        lib.Email = email;
        LiberacoesService.DarTudo(lib);
        await ctx.Db.SaveChangesAsync();

        string? senhaGerada = null;
        if (!jaEra || !ctx.Db.Credenciais.Any(c => c.Username == username))
            senhaGerada = await ctx.GerarNovaSenhaAsync(username, l.Id, "comum");

        return Obj(("ok", true), ("username", username), ("email", email),
            ("registered", true), ("senha_gerada", N(senhaGerada)));
    }

    public static async Task<JsonNode> ReplaceStoreManager(ActionContext ctx, JsonElement a)
    {
        var l = await ctx.LojaAsync(Args.Str(a, "storeId"));
        var novo = Args.Str(a, "newManagerUsername").Trim().ToLowerInvariant();
        // Trocar o super usuário apaga os usuários comuns da loja (regra do MVP).
        var antigos = await ctx.Db.Liberacoes.Where(u => u.LojaId == l.Id).ToListAsync();
        ctx.Db.Liberacoes.RemoveRange(antigos);
        var emailAntigo = l.SuperUsuarioEmail;
        l.SuperUsuarioUsername = novo;
        l.SuperUsuarioDesativado = false;
        await ctx.Db.SaveChangesAsync();

        var lib = new LiberacaoUsuario { LojaId = l.Id, Username = novo, Email = emailAntigo };
        LiberacoesService.DarTudo(lib);
        ctx.Db.Liberacoes.Add(lib);
        await ctx.Db.SaveChangesAsync();
        var senha = await ctx.GerarNovaSenhaAsync(novo, l.Id, "comum");
        return Obj(("ok", true), ("wiped_users", antigos.Count), ("senha_gerada", senha));
    }

    public static async Task<JsonNode> SetStoreActive(ActionContext ctx, JsonElement a)
    {
        var l = await ctx.LojaAsync(Args.Str(a, "storeId"));
        l.Ativa = Args.BoolOuNull(a, "active") ?? true;
        l.MotivoInativa = l.Ativa ? null : Args.StrOuNull(a, "reason");
        await ctx.Db.SaveChangesAsync();
        return Obj(("ok", true));
    }

    public static async Task<JsonNode> SetStoreManagerDisabled(ActionContext ctx, JsonElement a)
    {
        var l = await ctx.LojaAsync(Args.Str(a, "storeId"));
        // O super usuário nunca é excluído: só o ACESSO dele à loja é desativado.
        l.SuperUsuarioDesativado = Args.BoolOuNull(a, "disabled") ?? false;
        await ctx.Db.SaveChangesAsync();
        return Obj(("ok", true));
    }
}

/// <summary>Conjuntos prontos de liberações (fonte única — sem flag solta no código).</summary>
public static class LiberacoesService
{
    public static void DarTudo(LiberacaoUsuario u)
    {
        u.CriarAnuncios = u.PublicarAnuncios = u.AlterarPreco =
        u.EditarIdentidade = u.EditarBanner = u.EditarMargem = u.EditarLimiteFotos =
        u.EditarIndiceIa = u.ValidarPreco = u.VerRelatorios = true;
        u.AtualizadoEm = DateTime.UtcNow;
    }

    /// <summary>Usuário novo começa sem liberação de EDIÇÃO — ver os
    /// anúncios é de todos, não é liberação; o super usuário libera o resto.</summary>
    public static void DarPadraoNovo(LiberacaoUsuario u)
    {
        u.CriarAnuncios = u.PublicarAnuncios = u.AlterarPreco = u.EditarIdentidade =
        u.EditarBanner = u.EditarMargem = u.EditarLimiteFotos = u.EditarIndiceIa =
        u.ValidarPreco = u.VerRelatorios = false;
        u.AtualizadoEm = DateTime.UtcNow;
    }
}
