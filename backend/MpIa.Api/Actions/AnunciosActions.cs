using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using MpIa.Api.Domain;
using static MpIa.Api.Actions.Saida;

namespace MpIa.Api.Actions;

/// <summary>Anúncios: listagem paginada de cards, CRUD e o funil de estágios.</summary>
public static class AnunciosActions
{
    private static readonly string[] TodosEstagios =
        ["fotos", "cadastro", "revisao", "publicado", "pausado", "finalizado"];

    /// <summary>
    /// A lista de cards do painel — que É a lista de publicações (não
    /// existe função separada de publicações recentes). PAGINADA no
    /// servidor: com offset/limit devolve SÓ aquela página de cards
    /// (10, 20 ou 50, pela configuração de paginação), com a etapa e a
    /// busca aplicadas ANTES do Skip/Take. counts traz as contagens
    /// completas por etapa e total o total da loja; filtered_total é
    /// quantos anúncios casam com etapa/busca. Sem offset/limit,
    /// devolve todos os que casam (a tela de Relatórios usa assim).
    /// </summary>
    public static async Task<JsonNode> ListAds(ActionContext ctx, JsonElement a)
    {
        var lojaId = Args.Str(a, "storeId");
        var cfg = await ctx.ConfiguracaoAsync();
        var offset = Math.Max(0, Args.IntOuNull(a, "offset") ?? 0);
        var limit = Args.IntOuNull(a, "limit");
        var stage = Args.StrOuNull(a, "stage");
        var search = Args.StrOuNull(a, "search")?.Trim().ToLowerInvariant();

        var baseQ = ctx.Db.Anuncios.Where(x => x.LojaId == lojaId);
        var counts = new JsonObject();
        foreach (var e in TodosEstagios) counts[e] = await baseQ.CountAsync(r => r.Estagio == e);
        var total = await baseQ.CountAsync();

        var filtered = baseQ.AsQueryable();
        if (!string.IsNullOrEmpty(stage)) filtered = filtered.Where(x => x.Estagio == stage);
        if (!string.IsNullOrEmpty(search))
            filtered = filtered.Where(x =>
                x.Titulo.ToLower().Contains(search) ||
                (x.Sku != null && x.Sku.ToLower().Contains(search)) ||
                (x.CodigoBarras != null && x.CodigoBarras.ToLower().Contains(search)) ||
                (x.MlId != null && x.MlId.ToLower().Contains(search)));
        var filteredTotal = await filtered.CountAsync();
        var ordered = filtered.OrderByDescending(x => x.AtualizadoEm).ThenByDescending(x => x.Id);
        var pageRows = limit is null
            ? await ordered.ToListAsync()
            : await ordered.Skip(offset).Take(limit.Value).ToListAsync();
        return Obj(
            ("ads", new JsonArray(pageRows.Select(r => (JsonNode?)Anuncio(r, cfg)).ToArray())),
            ("counts", counts), ("total", total),
            ("filtered_total", filteredTotal),
            ("offset", offset), ("limit", limit ?? filteredTotal));
    }

    /// <summary>Lê os campos editáveis de um anúncio dos argumentos da action.</summary>
    private static void AplicarCampos(Anuncio ad, JsonElement a)
    {
        if (Args.Tem(a, "title")) ad.Titulo = Args.Str(a, "title");
        if (Args.Tem(a, "photoKey")) ad.FotoKey = Args.StrOuNull(a, "photoKey");
        if (Args.Tem(a, "price")) ad.Preco = Args.DecOuNull(a, "price");
        if (Args.Tem(a, "stock")) ad.Estoque = Args.IntOuNull(a, "stock");
        if (Args.Tem(a, "sku")) ad.Sku = Args.StrOuNull(a, "sku");
        if (Args.Tem(a, "barcode")) ad.CodigoBarras = Args.StrOuNull(a, "barcode");
        if (Args.Tem(a, "partNumber")) ad.PartNumber = Args.StrOuNull(a, "partNumber");
        if (Args.Tem(a, "oemCode")) ad.CodigoOem = Args.StrOuNull(a, "oemCode");
        if (Args.Tem(a, "mlId")) ad.MlId = Args.StrOuNull(a, "mlId");
        if (Args.Tem(a, "stage")) ad.Estagio = Args.Str(a, "stage");
        if (Args.Tem(a, "notes")) ad.Observacoes = Args.StrOuNull(a, "notes");
        ad.AtualizadoEm = DateTime.UtcNow;
    }

    public static async Task<JsonNode> CreateAd(ActionContext ctx, JsonElement a)
    {
        var ad = new Anuncio { LojaId = Args.Str(a, "storeId") };
        AplicarCampos(ad, a);
        ctx.Db.Anuncios.Add(ad);
        await ctx.Db.SaveChangesAsync();
        return Obj(("id", ad.Id));
    }

    public static async Task<JsonNode> UpdateAd(ActionContext ctx, JsonElement a)
    {
        var ad = await ctx.Db.Anuncios.FindAsync(Args.IntOuNull(a, "id"))
            ?? throw new Common.AppException("Anúncio não encontrado.");
        AplicarCampos(ad, a);
        await ctx.Db.SaveChangesAsync();
        return Obj(("ok", true));
    }

    public static async Task<JsonNode> SetAdStage(ActionContext ctx, JsonElement a)
    {
        var ad = await ctx.Db.Anuncios.FindAsync(Args.IntOuNull(a, "id"))
            ?? throw new Common.AppException("Anúncio não encontrado.");
        var estagio = Args.Str(a, "stage");
        // Ao PUBLICAR: carimba a identidade visual atual e pede o MLB ao
        // serviço do Mercado Livre (mock). Se o mock "falhar", o anúncio
        // guarda o retorno em ml_sync_* — a tela mostra "não alterado".
        if (estagio == "publicado")
        {
            var cfg = await ctx.ConfiguracaoAsync();
            ad.TemplateVersao = cfg.TemplateVersao;
            ad.TemplateAtivo = cfg.TemplateAtivo;
            var pub = await ctx.Ml.PublicarAsync(ad.Titulo, ad.Preco);
            if (pub.Atualizado)
            {
                ad.MlId = pub.MlId ?? ad.MlId;
                ad.MlSyncStatus = "sincronizado";
            }
            else ad.MlSyncStatus = "falhou";
            ad.MlSyncMensagem = pub.Mensagem;
        }
        ad.Estagio = estagio;
        ad.AtualizadoEm = DateTime.UtcNow;
        await ctx.Db.SaveChangesAsync();
        return Obj(("ok", true));
    }

    public static async Task<JsonNode> DeleteAd(ActionContext ctx, JsonElement a)
    {
        var ad = await ctx.Db.Anuncios.FindAsync(Args.IntOuNull(a, "id"));
        if (ad is not null)
        {
            ctx.Db.Anuncios.Remove(ad);
            await ctx.Db.SaveChangesAsync();
        }
        return Obj(("ok", true));
    }

    // Exemplos de catálogo (a seção catalogos.anuncios_exemplo do documento):
    // aqui, uma lista curta embutida serve de semente quando a loja está vazia.
    public static async Task<JsonNode> SeedExampleAds(ActionContext ctx, JsonElement a)
    {
        var lojaId = a.TryGetProperty("storeId", out var v) ? v.GetString()! : "uniao";
        if (await ctx.Db.Anuncios.AnyAsync(x => x.LojaId == lojaId))
            return Obj(("seeded", 0));
        var exemplos = new[]
        {
            ("Alternador 130A Hyundai Sonata / Kia Sorento 2006 a 2010", "alternador", 749.90m, 4, "ALT-130A-SON"),
            ("Farol Principal com Máscara Negra Fiat Uno — lado esquerdo", "farol", 349.90m, 3, "FAR-MN-LE"),
        };
        foreach (var (titulo, foto, preco, estoque, sku) in exemplos)
            ctx.Db.Anuncios.Add(new Anuncio
            {
                LojaId = lojaId, Titulo = titulo, FotoKey = foto, Preco = preco,
                Estoque = estoque, Sku = sku, Estagio = "publicado",
                Observacoes = "Anúncio exemplo — edite ou exclua quando quiser.",
            });
        await ctx.Db.SaveChangesAsync();
        return Obj(("seeded", exemplos.Length));
    }

    public static async Task<JsonNode> SeedPlatform(ActionContext ctx, JsonElement _)
    {
        // A plataforma é semeada pela importação do mock.json na subida
        // (banco vazio) — esta action só devolve as contagens atuais.
        return Obj(
            ("stores", await ctx.Db.Lojas.CountAsync()),
            ("users", await ctx.Db.Liberacoes.CountAsync()),
            ("ads", await ctx.Db.Anuncios.CountAsync()));
    }
}
