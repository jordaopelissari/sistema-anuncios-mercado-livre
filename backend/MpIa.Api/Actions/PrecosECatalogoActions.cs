using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using static MpIa.Api.Actions.Saida;

namespace MpIa.Api.Actions;

/// <summary>Consulta por código, catálogo de preços e análise de preços.</summary>
public static class PrecosECatalogoActions
{
    /// <summary>Faixa de preço "de acordo": ±12% do preço de mercado (mock ML).</summary>
    private const decimal FaixaPercent = 12m;

    // ── lookupByCode: consulta simples por SKU ou código de barras ───────────
    // Sem análise de foto: a base de consulta devolve os dados e a foto só
    // preenche o anúncio.
    public static async Task<JsonNode> LookupByCode(ActionContext ctx, JsonElement a)
    {
        var modo = Args.Str(a, "mode");
        var codigo = Args.Str(a, "code").Trim();
        var item = modo == "sku"
            ? await ctx.Db.CatalogoConsulta.FirstOrDefaultAsync(c => c.Sku == codigo)
            : await ctx.Db.CatalogoConsulta.FirstOrDefaultAsync(c => c.CodigoBarras == codigo);
        if (item is null) return Obj(("found", false), ("product", null));
        return Obj(("found", true), ("product", Obj(
            ("title", item.Titulo), ("vehicle", item.Veiculo), ("years", item.Anos),
            ("side", item.Lado), ("condition", item.Condicao),
            ("part_number", item.PartNumber), ("oem", item.Oem),
            ("price", item.Preco), ("stock", item.Estoque),
            ("sku", item.Sku), ("barcode", item.CodigoBarras),
            ("photo_key", N(item.FotoKey)))));
    }

    // ── seedPriceCatalog: garante preço de mercado p/ a análise (mock) ───────
    public static async Task<JsonNode> SeedPriceCatalog(ActionContext ctx, JsonElement a)
    {
        var lojaId = Args.Str(a, "storeId");
        var anuncios = await ctx.Db.Anuncios.Where(x => x.LojaId == lojaId).ToListAsync();
        var atribuidos = 0;
        foreach (var ad in anuncios.Where(x => x.PrecoMercado is null && x.Preco is not null))
        {
            var (mercado, _) = await ctx.Ml.CompararPrecoAsync(ad.Id, ad.Preco!.Value, null);
            ad.PrecoMercado = mercado;
            atribuidos++;
        }
        await ctx.Db.SaveChangesAsync();
        return Obj(("added", 0), ("assigned", atribuidos), ("total", anuncios.Count));
    }

    // ── getPriceAnalysis ─────────────────────────────────────────────────────
    public static async Task<JsonNode> GetPriceAnalysis(ActionContext ctx, JsonElement a)
    {
        var lojaId = Args.Str(a, "storeId");
        var anuncios = await ctx.Db.Anuncios
            .Where(x => x.LojaId == lojaId && x.Preco != null)
            .OrderByDescending(x => x.AtualizadoEm).ToListAsync();

        var itens = new JsonArray();
        int ok = 0, acima = 0, abaixo = 0;
        foreach (var ad in anuncios)
        {
            var preco = ad.Preco!.Value;
            var (mercado, comparaveis) = await ctx.Ml.CompararPrecoAsync(ad.Id, preco, ad.PrecoMercado);
            var min = Math.Round(mercado * (1 - FaixaPercent / 100m), 2);
            var max = Math.Round(mercado * (1 + FaixaPercent / 100m), 2);
            var status = preco > max ? "acima" : preco < min ? "abaixo" : "ok";
            if (status == "ok") ok++; else if (status == "acima") acima++; else abaixo++;
            var desvio = mercado == 0 ? 0m : Math.Round((preco - mercado) / mercado * 100m, 1);
            itens.Add(Obj(
                ("id", ad.Id), ("title", ad.Titulo), ("photo_key", N(ad.FotoKey)),
                ("ml_id", N(ad.MlId)), ("active", ad.Estagio == "publicado"),
                ("price", preco), ("market_price", mercado),
                ("band_min", min), ("band_max", max), ("comparables", comparaveis),
                ("deviation_pct", desvio), ("status", status),
                ("ml_sync_status", N(ad.MlSyncStatus)),
                ("ml_sync_message", N(ad.MlSyncMensagem))));
        }
        return Obj(
            ("items", itens),
            ("summary", Obj(
                ("total", anuncios.Count), ("wrong", acima + abaixo),
                ("above", acima), ("below", abaixo), ("ok", ok),
                ("catalog_total", anuncios.Count))));
    }

    // ── applyPriceCorrections: no máx. 50 por vez (a tela manda até 5) ───────
    public static async Task<JsonNode> ApplyPriceCorrections(ActionContext ctx, JsonElement a)
    {
        if (!a.TryGetProperty("corrections", out var correcoes))
            throw new Common.AppException("Nenhuma correção enviada.");
        var resultados = new JsonArray();
        foreach (var c in correcoes.EnumerateArray())
        {
            var id = c.GetProperty("id").GetInt32();
            var preco = c.GetProperty("price").GetDecimal();
            var ad = await ctx.Db.Anuncios.FindAsync(id);
            if (ad is null) continue;
            ad.Preco = preco;
            ad.AtualizadoEm = DateTime.UtcNow;
            // A correção tenta republicar no ML (mock): guarda o retorno.
            var pub = await ctx.Ml.PublicarAsync(ad.Titulo, preco);
            ad.MlSyncStatus = pub.Atualizado ? "sincronizado" : "falhou";
            ad.MlSyncMensagem = pub.Mensagem;
            resultados.Add(Obj(("id", id), ("ml_updated", pub.Atualizado),
                ("message", pub.Mensagem)));
        }
        await ctx.Db.SaveChangesAsync();
        return Obj(("results", resultados));
    }
}
