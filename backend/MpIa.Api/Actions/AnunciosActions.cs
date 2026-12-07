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
    /// (10, 20 ou 50, pela configuração de paginação), com a etapa, a
    /// busca E a ordenação (o organizador: recentes, preco_crescente,
    /// preco_decrescente, nome_az ou nome_za) aplicados ANTES do
    /// Skip/Take. counts traz as contagens completas por etapa e total
    /// o total da loja; filtered_total é quantos anúncios casam com
    /// etapa/busca. Sem offset/limit, devolve todos os que casam.
    /// </summary>
    public static async Task<JsonNode> ListAds(ActionContext ctx, JsonElement a)
    {
        var lojaId = Args.Str(a, "storeId");
        var cfg = await ctx.ConfiguracaoAsync();
        var offset = Math.Max(0, Args.IntOuNull(a, "offset") ?? 0);
        var limit = Args.IntOuNull(a, "limit");
        var stage = Args.StrOuNull(a, "stage");
        var search = Args.StrOuNull(a, "search")?.Trim().ToLowerInvariant();
        var sort = Args.StrOuNull(a, "sort");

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
        var rows = await filtered
            .OrderByDescending(x => x.AtualizadoEm).ThenByDescending(x => x.Id)
            .ToListAsync();
        // A ordem do organizador, antes do corte da página — a mesma
        // que o mock TS aplica (ver OrdenarAnuncios).
        var ordered = OrdenarAnuncios(rows, sort);
        var pageRows = limit is null
            ? ordered
            : ordered.Skip(offset).Take(limit.Value).ToList();
        return Obj(
            ("ads", new JsonArray(pageRows.Select(r => (JsonNode?)Anuncio(r, cfg)).ToArray())),
            ("counts", counts), ("total", total),
            ("filtered_total", filteredTotal),
            ("offset", offset), ("limit", limit ?? filteredTotal));
    }

    /// <summary>
    /// UMA página de UM relatório de UMA loja, paginada no servidor
    /// com offset + limit — toda lista paginada do sistema funciona
    /// assim: o front pede exatamente uma página (offset = página ×
    /// limit) e renderiza só ela. Os tipos espelham a tela de
    /// Relatórios: abertos (fotos/cadastro/revisao), publicados,
    /// pausados, finalizados e vendas (os finalizados, cujo ganho o
    /// front calcula com a taxa de venda). A ordenação opcional é o
    /// organizador da tela — recentes (padrão), preco_crescente,
    /// preco_decrescente, nome_az ou nome_za — aplicada antes do
    /// corte offset/limit. A resposta traz também o TOTAL de linhas
    /// do relatório, para o front saber quantas páginas existem. A
    /// exportação para PDF/Excel chama esta mesma action com offset 0
    /// e um limit que cobre o relatório inteiro, na ordenação da tela
    /// — a exportação leva SEMPRE tudo, nunca só a página na tela.
    /// </summary>
    public static async Task<JsonNode> GetReportAds(ActionContext ctx, JsonElement a)
    {
        var lojaId = Args.Str(a, "storeId");
        var cfg = await ctx.ConfiguracaoAsync();
        var report = Args.Str(a, "report");
        var offset = Math.Clamp(Args.IntOuNull(a, "offset") ?? 0, 0, 100000);
        var limit = Math.Clamp(Args.IntOuNull(a, "limit") ?? 10, 1, 1000);
        var sort = Args.StrOuNull(a, "sort");

        string[] stages = report switch
        {
            "abertos" => ["fotos", "cadastro", "revisao"],
            "publicados" => ["publicado"],
            "pausados" => ["pausado"],
            "finalizados" => ["finalizado"],
            "vendas" => ["finalizado"],
            _ => ["finalizado"],
        };
        var rows = await ctx.Db.Anuncios
            .Where(x => x.LojaId == lojaId && stages.Contains(x.Estagio))
            .OrderByDescending(x => x.AtualizadoEm).ThenByDescending(x => x.Id)
            .ToListAsync();
        var ordered = OrdenarAnuncios(rows, sort);
        var pageRows = ordered.Skip(offset).Take(limit).ToList();
        return Obj(
            ("ads", new JsonArray(pageRows.Select(r => (JsonNode?)Anuncio(r, cfg)).ToArray())),
            ("total", rows.Count));
    }

    /// <summary>
    /// UMA página da fila de republicação em massa de UMA loja — as
    /// publicações vivas (publicado/pausado) que o backend marca
    /// template_outdated — paginada no servidor com offset + limit,
    /// como toda lista paginada do sistema: o front pede exatamente
    /// uma página (offset = página × limit, o tamanho próprio da fila,
    /// 10, 20 ou 50) e renderiza só ela, para a fila ser trabalhada
    /// de pouco em pouco, um lote por vez. A ordenação opcional é o
    /// organizador da tela — recentes (padrão), preco_crescente,
    /// preco_decrescente, nome_az ou nome_za — aplicada antes do
    /// corte offset/limit. A resposta traz também o TOTAL de linhas
    /// da fila, para o front saber quantas páginas existem.
    /// </summary>
    public static async Task<JsonNode> GetRepublishQueue(ActionContext ctx, JsonElement a)
    {
        var lojaId = Args.Str(a, "storeId");
        var cfg = await ctx.ConfiguracaoAsync();
        var offset = Math.Clamp(Args.IntOuNull(a, "offset") ?? 0, 0, 100000);
        var limit = Math.Clamp(Args.IntOuNull(a, "limit") ?? 10, 1, 1000);
        var sort = Args.StrOuNull(a, "sort");

        var rows = await ctx.Db.Anuncios
            .Where(x => x.LojaId == lojaId)
            .OrderByDescending(x => x.AtualizadoEm).ThenByDescending(x => x.Id)
            .ToListAsync();
        var queue = rows.Where(r => IdentidadeDesatualizada(r, cfg)).ToList();
        var ordered = OrdenarAnuncios(queue, sort);
        var pageRows = ordered.Skip(offset).Take(limit).ToList();
        return Obj(
            ("ads", new JsonArray(pageRows.Select(r => (JsonNode?)Anuncio(r, cfg)).ToArray())),
            ("total", queue.Count));
    }

    /// <summary>
    /// Quantos anúncios de UMA loja o backend marca template_outdated
    /// no momento — o tamanho da fila de republicação em massa,
    /// pesquisado POR CONTA PRÓPRIA. A tela inicial pede essa contagem
    /// ao entrar nela (e depois de tudo que pode mexer nela), porque o
    /// número muda de dois jeitos — a identidade muda nas
    /// Configurações, ou um anúncio é movido para Publicado — e a
    /// lista de anúncios em cache sozinha continuaria mostrando o
    /// valor velho: o botão "Republicar identidade" só existe quando
    /// essa contagem está acima de zero, e o selo dele é essa contagem.
    /// Nenhuma coluna nova: a contagem usa a mesma regra da fila
    /// (IdentidadeDesatualizada, que lê o carimbo nulo como versão 1
    /// com o HTML ligado, como o mock TS).
    /// </summary>
    public static async Task<JsonNode> GetRepublishCount(ActionContext ctx, JsonElement a)
    {
        var lojaId = Args.Str(a, "storeId");
        var cfg = await ctx.ConfiguracaoAsync();

        var rows = await ctx.Db.Anuncios
            .Where(x => x.LojaId == lojaId)
            .ToListAsync();
        var count = rows.Count(r => IdentidadeDesatualizada(r, cfg));
        return Obj(("count", count));
    }

    /// <summary>
    /// Republicação em massa com a nova identidade visual: os anúncios
    /// publicados da loja que o usuário selecionou na fila de
    /// republicação são recarimbados com o estado ATUAL da identidade
    /// (versão do modelo + interruptor do HTML), para o aviso de
    /// desatualizado sumir, e a republicação fica REGISTRADA em cada
    /// anúncio (template_republicado_em). A republicação no Mercado
    /// Livre em si é simulada no MVP, como o sync de preço: a
    /// descrição sairia de novo com o HTML atual da identidade (ou só
    /// o texto, com a identidade desligada). Anúncios que não estão
    /// desatualizados — ou não são da loja — são pulados e relatados
    /// um a um. A função é de quem tem a liberação "Mudar a
    /// identidade visual" (edit_identity) — a mesma que muda a
    /// identidade; a cobrança é no front (mock), como nas outras
    /// liberações.
    /// </summary>
    public static async Task<JsonNode> RepublishAdsWithNewIdentity(ActionContext ctx, JsonElement a)
    {
        var lojaId = Args.Str(a, "storeId");
        var cfg = await ctx.ConfiguracaoAsync();
        if (!a.TryGetProperty("ids", out var ids) || ids.ValueKind != JsonValueKind.Array)
            throw new Common.AppException("Nenhum anúncio enviado.");
        var listaIds = ids.EnumerateArray().Select(e => e.GetInt32()).ToList();
        if (listaIds.Count is < 1 or > 500)
            throw new Common.AppException("Envie de 1 a 500 anúncios por vez.");
        var agora = DateTime.UtcNow;
        var resultados = new JsonArray();
        var republicados = 0;
        foreach (var id in listaIds)
        {
            var ad = await ctx.Db.Anuncios
                .FirstOrDefaultAsync(x => x.Id == id && x.LojaId == lojaId);
            if (ad is null)
            {
                resultados.Add(Obj(("id", id), ("republished", false),
                    ("message", "Anúncio não encontrado nesta conta.")));
                continue;
            }
            if (!IdentidadeDesatualizada(ad, cfg))
            {
                resultados.Add(Obj(("id", id), ("republished", false),
                    ("message", "Este anúncio já está com a identidade atual — nada para republicar.")));
                continue;
            }
            ad.TemplateVersao = cfg.TemplateVersao;
            ad.TemplateAtivo = cfg.TemplateAtivo;
            ad.TemplateRepublicadoEm = agora;
            ad.AtualizadoEm = agora;
            republicados++;
            resultados.Add(Obj(("id", id), ("republished", true),
                ("message", $"Republicado com a nova identidade (versão {cfg.TemplateVersao}) — a descrição foi atualizada na publicação do Mercado Livre (simulação do MVP).")));
        }
        await ctx.Db.SaveChangesAsync();
        return Obj(("results", resultados),
            ("republished_count", republicados),
            ("template_version", cfg.TemplateVersao));
    }

    /// <summary>O organizador das listas, no servidor: as mesmas cinco
    /// ordens do seletor "Ordenar por" do front (ver ListSort no
    /// cliente) e do mock TS. Aplicada ANTES do corte offset/limit —
    /// ordenar só a página na tela embaralharia a lista entre as
    /// páginas. "recentes" é o padrão (atualizados por último primeiro,
    /// a ordem em que as linhas já chegam); nas ordens por preço, os
    /// anúncios sem preço ficam sempre por último, nas duas direções.</summary>
    private static List<Anuncio> OrdenarAnuncios(List<Anuncio> rows, string? sort)
    {
        if (string.IsNullOrEmpty(sort) || sort == "recentes") return rows;
        var ordered = rows.ToList();
        var cmp = System.Globalization.CultureInfo.GetCultureInfo("pt-BR").CompareInfo;
        if (sort == "nome_az")
            ordered.Sort((x, y) => cmp.Compare(x.Titulo, y.Titulo, System.Globalization.CompareOptions.IgnoreCase));
        else if (sort == "nome_za")
            ordered.Sort((x, y) => -cmp.Compare(x.Titulo, y.Titulo, System.Globalization.CompareOptions.IgnoreCase));
        else if (sort == "preco_crescente" || sort == "preco_decrescente")
        {
            var dir = sort == "preco_crescente" ? 1 : -1;
            ordered.Sort((x, y) =>
            {
                if (x.Preco is null && y.Preco is null) return 0;
                if (x.Preco is null) return 1; // sem preço sempre por último
                if (y.Preco is null) return -1;
                return decimal.Compare(x.Preco.Value, y.Preco.Value) * dir;
            });
        }
        return ordered;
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

    // ── Catálogo ampliado da União (teste de paginação) ─────────────────────
    // Completa os anúncios da União até 300 com combinações DETERMINÍSTICAS
    // de peças × veículos (SKUs com o prefixo "CAT-"), inserindo só o que
    // falta e sem tocar nas linhas existentes. Idempotente — rodar de novo
    // não adiciona nada. É o mesmo algoritmo do mock TypeScript.
    private static readonly (string Nome, decimal Base, string Foto)[] BulkPecas =
    [
        ("Alternador 130A", 749.90m, "alternador"),
        ("Amortecedor Dianteiro a Gás", 389.90m, "amortecedor-diant"),
        ("Amortecedor Traseiro a Gás", 289.90m, "amortecedor"),
        ("Farol Principal Máscara Negra", 459.90m, "farol"),
        ("Bomba de Combustível Elétrica", 189.90m, "bomba"),
        ("Kit Embreagem Completo", 899.90m, "embreagem"),
        ("Pastilha de Freio Dianteira", 119.90m, "pastilha"),
        ("Radiador de Água do Motor", 649.90m, "radiador"),
        ("Retrovisor Externo Elétrico", 249.90m, "retrovisor"),
        ("Kit Correia Dentada + Tensor", 399.90m, "correia"),
        ("Bateria 60Ah Livre de Manutenção", 549.90m, "bateria"),
        ("Motor de Partida 12V", 599.90m, "alternador"),
        ("Disco de Freio Ventilado", 219.90m, "pastilha"),
        ("Cilindro Mestre de Embreagem", 329.90m, "embreagem"),
        ("Bomba d'Água do Motor", 279.90m, "bomba"),
        ("Ventoinha do Radiador com Defletor", 449.90m, "radiador"),
        ("Lanterna Traseira LED", 379.90m, "farol"),
        ("Espelho Retrovisor com Seta", 299.90m, "retrovisor"),
        ("Correia Poly-V do Alternador", 89.90m, "correia"),
        ("Bateria 70Ah Partida a Frio", 629.90m, "bateria"),
        ("Regulador de Voltagem do Alternador", 159.90m, "alternador"),
        ("Kit Amortecedor + Batente", 519.90m, "amortecedor"),
        ("Farol de Milha com Suporte", 199.90m, "farol"),
        ("Refil da Bomba de Combustível", 129.90m, "bomba"),
    ];

    private static readonly string[] BulkVeiculos =
    [
        "Gol G5/G6 2008 a 2016", "Uno Mille 2004 a 2013", "Palio Fire 2001 a 2017",
        "Corsa Classic 2003 a 2016", "Onix / Prisma 2013 a 2019", "HB20 2012 a 2019",
        "Ka / Fiesta Rocam 2003 a 2014", "Sandero / Logan 2008 a 2014",
        "Civic G9 2012 a 2016", "Corolla 2009 a 2014", "Hilux 2005 a 2015",
        "Strada Working 2009 a 2020", "Saveiro G6 2014 a 2023", "Montana 2011 a 2021",
        "EcoSport 2003 a 2012", "Duster 2012 a 2020",
    ];

    private static readonly string[] BulkEstagios =
    [
        "publicado", "publicado", "publicado", "publicado", "publicado",
        "publicado", "pausado", "publicado", "publicado", "finalizado",
        "publicado", "revisao", "publicado", "pausado", "cadastro",
        "publicado", "publicado", "finalizado", "fotos", "publicado",
    ];

    public static async Task<JsonNode> SeedUniaoCatalog300(ActionContext ctx, JsonElement _)
    {
        const int alvo = 300;
        var existentes = await ctx.Db.Anuncios
            .Where(x => x.LojaId == "uniao").Select(x => x.Sku).ToListAsync();
        var faltam = alvo - existentes.Count;
        if (faltam <= 0) return Obj(("added", 0), ("total", existentes.Count));
        var usados = new HashSet<string>(existentes.Where(s => s is not null)!);
        var agora = DateTime.UtcNow;
        var seq = 0;
        for (var i = 0; i < faltam; i++)
        {
            var peca = BulkPecas[i % BulkPecas.Length];
            var veiculo = BulkVeiculos[(i * 5 + i / BulkPecas.Length) % BulkVeiculos.Length];
            string sku;
            do { seq++; sku = $"CAT-{seq:D4}"; } while (usados.Contains(sku));
            usados.Add(sku);
            var estagio = BulkEstagios[i % BulkEstagios.Length];
            var publicado = estagio is "publicado" or "pausado" or "finalizado";
            var wobble = (i * 37) % 160 - 70;
            var preco = Math.Max(29.90m, Math.Floor(peca.Base + wobble) + 0.90m);
            var quando = agora.AddHours(-(i + 40));
            ctx.Db.Anuncios.Add(new Anuncio
            {
                LojaId = "uniao",
                Titulo = $"{peca.Nome} {veiculo}",
                FotoKey = peca.Foto,
                Preco = preco,
                Estoque = (i * 7) % 20 + 1,
                Sku = sku,
                MlId = publicado ? $"MLB{4020000000L + i * 137}" : null,
                Estagio = estagio,
                Observacoes = "Anúncio de exemplo do catálogo ampliado (paginação).",
                CriadoEm = quando,
                AtualizadoEm = quando,
            });
        }
        await ctx.Db.SaveChangesAsync();
        return Obj(("added", faltam), ("total", existentes.Count + faltam));
    }
}
