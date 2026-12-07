using System.Text.Json;
using System.Text.Json.Nodes;
using MpIa.Api.Common;
using MpIa.Api.Data;
using MpIa.Api.Domain;
using MpIa.Api.Services;

namespace MpIa.Api.Actions;

/// <summary>
/// O contexto de UMA chamada de action: o banco, quem está chamando
/// (username/papel do Bearer, quando há) e os serviços compartilhados.
/// É o equivalente ao `ctx` das actions TypeScript do mock.
/// </summary>
public class ActionContext(
    AppDbContext db,
    IConfiguration config,
    TokenService tokens,
    IMercadoLivreService mercadoLivre,
    IIaCatalogacaoService ia,
    string? username,
    string? papel)
{
    public AppDbContext Db { get; } = db;
    public IConfiguration Config { get; } = config;
    public TokenService Tokens { get; } = tokens;
    public IMercadoLivreService Ml { get; } = mercadoLivre;
    public IIaCatalogacaoService Ia { get; } = ia;
    public string? Username { get; } = username;
    public string? Papel { get; } = papel;
    public bool EhAdmin => Papel == "admin";

    public async Task<Configuracao> ConfiguracaoAsync()
    {
        var cfg = await Db.Configuracoes.FindAsync(1);
        if (cfg is null)
        {
            cfg = new Configuracao { Id = 1 };
            Db.Configuracoes.Add(cfg);
            await Db.SaveChangesAsync();
        }
        return cfg;
    }

    public async Task<Loja> LojaAsync(string lojaId) =>
        await Db.Lojas.FindAsync(lojaId)
        ?? throw new AppException($"Loja '{lojaId}' não encontrada.");

    /// <summary>Comprimento da senha gerada (dev/mock: 3; produção: configurar).</summary>
    public int ComprimentoSenhaGerada => Config.GetValue("Senhas:ComprimentoGerada", 3);

    /// <summary>
    /// Troca o hash da credencial do usuário e devolve a senha em texto —
    /// ela só existe nesta resposta (avisar "anote agora"). Nada é enviado
    /// por e-mail. Sem credencial ainda, cria uma nova.
    /// </summary>
    public async Task<string> GerarNovaSenhaAsync(string username, string? lojaId, string papel)
    {
        var senha = Aleatorio.GerarSenha(ComprimentoSenhaGerada);
        var cred = Db.Credenciais.FirstOrDefault(c => c.Username == username);
        if (cred is null)
        {
            cred = new Credencial { Username = username, LojaId = lojaId, Papel = papel };
            Db.Credenciais.Add(cred);
        }
        cred.SenhaHash = SenhaService.Hash(senha);
        cred.AtualizadoEm = DateTime.UtcNow;
        await Db.SaveChangesAsync();
        return senha;
    }
}

/// <summary>Leitura tolerante dos argumentos (o front manda JSON; validamos aqui).</summary>
public static class Args
{
    public static string Str(JsonElement a, string nome, bool obrigatorio = true)
    {
        if (a.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String)
            return v.GetString()!;
        if (obrigatorio) throw new AppException($"Campo '{nome}' é obrigatório.");
        return "";
    }

    public static string? StrOuNull(JsonElement a, string nome) =>
        a.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    public static bool? BoolOuNull(JsonElement a, string nome) =>
        a.TryGetProperty(nome, out var v) && (v.ValueKind is JsonValueKind.True or JsonValueKind.False)
            ? v.GetBoolean() : null;

    public static int? IntOuNull(JsonElement a, string nome) =>
        a.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;

    public static decimal? DecOuNull(JsonElement a, string nome) =>
        a.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDecimal() : null;

    public static double? DoubleOuNull(JsonElement a, string nome) =>
        a.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;

    public static bool Tem(JsonElement a, string nome) => a.TryGetProperty(nome, out _);
}

/// <summary>Montagem das respostas no formato EXATO que o front espera (snake_case).</summary>
public static class Saida
{
    public static JsonObject Obj(params (string Nome, JsonNode? Valor)[] campos)
    {
        var o = new JsonObject();
        foreach (var (nome, valor) in campos) o[nome] = valor;
        return o;
    }

    public static JsonNode? N(string? v) => v is null ? null : JsonValue.Create(v);
    public static JsonNode? N(decimal? v) => v is null ? null : JsonValue.Create(v.Value);
    public static JsonNode? N(int? v) => v is null ? null : JsonValue.Create(v.Value);
    public static JsonNode? N(bool? v) => v is null ? null : JsonValue.Create(v.Value);
    public static string Iso(DateTime d) =>
        d.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ");

    /// <summary>Um anúncio no formato `adShape` do front.</summary>
    public static JsonObject Anuncio(Anuncio a, Configuracao cfgAtual)
    {
        var desatualizado = IdentidadeDesatualizada(a, cfgAtual);
        return Obj(
            ("id", a.Id), ("title", a.Titulo), ("photo_key", N(a.FotoKey)),
            ("price", N(a.Preco)), ("stock", N(a.Estoque)), ("sku", N(a.Sku)),
            ("barcode", N(a.CodigoBarras)), ("part_number", N(a.PartNumber)),
            ("oem_code", N(a.CodigoOem)), ("ml_id", N(a.MlId)),
            ("stage", a.Estagio), ("notes", N(a.Observacoes)),
            ("template_version", N(a.TemplateVersao)),
            ("template_enabled", N(a.TemplateAtivo)),
            ("template_outdated", desatualizado),
            ("template_republished_at", a.TemplateRepublicadoEm is null
                ? null : Iso(a.TemplateRepublicadoEm.Value)),
            ("market_price", N(a.PrecoMercado)),
            ("ml_sync_status", N(a.MlSyncStatus)),
            ("ml_sync_message", N(a.MlSyncMensagem)),
            ("created_at", Iso(a.CriadoEm)), ("updated_at", Iso(a.AtualizadoEm)));
    }

    /// <summary>A validação do backend de UM anúncio contra a identidade
    /// atual — a mesma do mock TS (ver templateOutdated em template.ts):
    /// uma publicação viva (publicado/pausado) está desatualizada quando
    /// a identidade com que saiu — versão ou interruptor — difere da
    /// atual. Carimbos antigos nulos valem como versão 1 com o HTML
    /// ligado (o estado padrão da identidade quando aqueles anúncios
    /// foram publicados).</summary>
    public static bool IdentidadeDesatualizada(Anuncio a, Configuracao cfgAtual)
    {
        if (a.Estagio is not ("publicado" or "pausado")) return false;
        return (a.TemplateVersao ?? 1) != cfgAtual.TemplateVersao
            || (a.TemplateAtivo ?? true) != cfgAtual.TemplateAtivo;
    }

    /// <summary>As 10 flags de liberação de um usuário, no formato do front.
    /// (Ver os anúncios NÃO é liberação: todo usuário da loja vê.)</summary>
    public static JsonObject Liberacoes(LiberacaoUsuario u) => Obj(
        ("username", u.Username), ("email", N(u.Email)),
        ("create_ads", u.CriarAnuncios),
        ("publish_ads", u.PublicarAnuncios), ("change_price", u.AlterarPreco),
        ("edit_identity", u.EditarIdentidade), ("edit_banner", u.EditarBanner),
        ("edit_margin", u.EditarMargem), ("edit_photo_limit", u.EditarLimiteFotos),
        ("edit_ai_threshold", u.EditarIndiceIa),
        ("validate_price", u.ValidarPreco),
        ("view_reports", u.VerRelatorios));
}
