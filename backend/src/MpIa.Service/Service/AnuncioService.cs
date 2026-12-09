using AutoMapper;
using MpIa.Domain;
using MpIa.Repository;

namespace MpIa.Service;

/// <summary>Anúncios: listagem paginada de cards, CRUD e o funil de estágios.</summary>
public sealed class AnuncioService(
    IAnuncioRepository anuncios,
    IConfiguracaoRepository configuracoes,
    IMapper mapper,
    IMercadoLivreService ml,
    CacheService cache)
{
    public async Task<ListAdsResponseDto> ListarAsync(
        string lojaId, string? stage, string? search, string? sort,
        int offset, int? limit, CancellationToken ct = default)
    {
        var (rows, contagens) = await anuncios.ListarAsync(
            lojaId, stage, search, sort, offset, limit, ct);
        return new ListAdsResponseDto(
            mapper.Map<IReadOnlyList<AnuncioDto>>(rows),
            new Dictionary<string, long>
            {
                ["fotos"] = contagens.Fotos,
                ["cadastro"] = contagens.Cadastro,
                ["revisao"] = contagens.Revisao,
                ["publicado"] = contagens.Publicado,
                ["pausado"] = contagens.Pausado,
                ["finalizado"] = contagens.Finalizado,
            },
            contagens.Total,
            contagens.Filtrado,
            offset,
            limit ?? contagens.Filtrado);
    }

    public async Task<AnuncioDto> ObterAsync(int id, CancellationToken ct = default)
    {
        var ad = await anuncios.ObterAsync(id, ct)
            ?? throw new AppException("Anúncio não encontrado.");
        return mapper.Map<AnuncioDto>(ad);
    }

    public async Task<int> CriarAsync(AnuncioUpsertDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Title))
            throw new AppException("O título do anúncio é obrigatório.");
        if (string.IsNullOrWhiteSpace(dto.StoreId))
            throw new AppException("A loja do anúncio é obrigatória.");
        var agora = DateTime.UtcNow;
        var ad = new Anuncio
        {
            LojaId = dto.StoreId,
            CriadoEm = agora,
            AtualizadoEm = agora,
        };
        AplicarCampos(ad, dto);
        var id = await anuncios.CriarAsync(ad, ct);
        await cache.InvalidarAsync(CacheService.ChaveContagemRepublicacao(dto.StoreId), ct);
        return id;
    }

    public async Task AtualizarAsync(int id, AnuncioUpsertDto dto, CancellationToken ct = default)
    {
        var ad = await anuncios.ObterAsync(id, ct)
            ?? throw new AppException("Anúncio não encontrado.");
        AplicarCampos(ad, dto);
        await anuncios.AtualizarAsync(ad, ct);
        await cache.InvalidarAsync(CacheService.ChaveContagemRepublicacao(ad.LojaId), ct);
    }

    /// <summary>Lê os campos editáveis dos argumentos: só os campos
    /// ENVIADOS são aplicados — os demais mantêm o valor atual.</summary>
    private static void AplicarCampos(Anuncio ad, AnuncioUpsertDto dto)
    {
        var e = dto.CamposEnviados;
        if (e.Contains("title")) ad.Titulo = dto.Title!;
        if (e.Contains("photo_key")) ad.FotoKey = dto.PhotoKey;
        if (e.Contains("price")) ad.Preco = dto.Price;
        if (e.Contains("stock")) ad.Estoque = dto.Stock;
        if (e.Contains("sku")) ad.Sku = dto.Sku;
        if (e.Contains("barcode")) ad.CodigoBarras = dto.Barcode;
        if (e.Contains("part_number")) ad.PartNumber = dto.PartNumber;
        if (e.Contains("oem_code")) ad.CodigoOem = dto.OemCode;
        if (e.Contains("ml_id")) ad.MlId = dto.MlId;
        if (e.Contains("stage")) ad.Estagio = dto.Stage!;
        if (e.Contains("notes")) ad.Observacoes = dto.Notes;
        ad.AtualizadoEm = DateTime.UtcNow;
    }

    public async Task MudarEstagioAsync(int id, string estagio, CancellationToken ct = default)
    {
        var ad = await anuncios.ObterAsync(id, ct)
            ?? throw new AppException("Anúncio não encontrado.");
        // Ao PUBLICAR: carimba a identidade visual atual e pede o MLB ao
        // serviço do Mercado Livre (simulado). Se a simulação "falhar", o
        // anúncio guarda o retorno em ml_sync_* — a tela mostra "não alterado".
        if (estagio == "publicado")
        {
            var cfg = await ObterConfiguracaoAsync(ct);
            ad.TemplateVersao = cfg.TemplateVersao;
            ad.TemplateAtivo = cfg.TemplateAtivo;
            var pub = await ml.PublicarAsync(ad.Titulo, ad.Preco);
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
        await anuncios.AtualizarAsync(ad, ct);
        await cache.InvalidarAsync(CacheService.ChaveContagemRepublicacao(ad.LojaId), ct);
    }

    public async Task ExcluirAsync(int id, CancellationToken ct = default)
    {
        var ad = await anuncios.ObterAsync(id, ct);
        await anuncios.ExcluirAsync(id, ct);
        if (ad is not null)
            await cache.InvalidarAsync(CacheService.ChaveContagemRepublicacao(ad.LojaId), ct);
    }

    // Exemplos de catálogo: uma lista curta embutida serve de semente
    // quando a loja está vazia.
    public async Task<int> SeedExemploAsync(string lojaId, CancellationToken ct = default)
    {
        var (_, contagens) = await anuncios.ListarAsync(lojaId, null, null, null, 0, 1, ct);
        if (contagens.Total > 0) return 0;
        var agora = DateTime.UtcNow;
        var exemplos = new[]
        {
            ("Alternador 130A Hyundai Sonata / Kia Sorento 2006 a 2010", "alternador", 749.90m, 4, "ALT-130A-SON"),
            ("Farol Principal com Máscara Negra Fiat Uno — lado esquerdo", "farol", 349.90m, 3, "FAR-MN-LE"),
        };
        foreach (var (titulo, foto, preco, estoque, sku) in exemplos)
            await anuncios.CriarAsync(new Anuncio
            {
                LojaId = lojaId, Titulo = titulo, FotoKey = foto, Preco = preco,
                Estoque = estoque, Sku = sku, Estagio = "publicado",
                Observacoes = "Anúncio exemplo — edite ou exclua quando quiser.",
                CriadoEm = agora, AtualizadoEm = agora,
            }, ct);
        return exemplos.Length;
    }

    // ── Catálogo ampliado da União (teste de paginação) ─────────────────────
    // Completa os anúncios da União até 300 com combinações DETERMINÍSTICAS
    // de peças × veículos (SKUs com o prefixo "CAT-"), inserindo só o que
    // falta e sem tocar nas linhas existentes. Idempotente — rodar de novo
    // não adiciona nada. O seed (database/seed.sql) já traz os 300; esta
    // operação só cobre um banco que por algum motivo esteja incompleto.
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

    public async Task<(int Added, int Total)> SeedCatalogoUniao300Async(CancellationToken ct = default)
    {
        const int alvo = 300;
        var (existentes, _) = await anuncios.ListarAsync("uniao", null, null, null, 0, null, ct);
        // Listar sem limit devolve todos — precisamos só dos SKUs.
        var usados = new HashSet<string>(
            existentes.Where(a => a.Sku is not null).Select(a => a.Sku!));
        var totalAtual = existentes.Count;
        var faltam = alvo - totalAtual;
        if (faltam <= 0) return (0, totalAtual);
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
            await anuncios.CriarAsync(new Anuncio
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
            }, ct);
        }
        return (faltam, totalAtual + faltam);
    }

    private async Task<Configuracao> ObterConfiguracaoAsync(CancellationToken ct)
    {
        var cfg = await configuracoes.ObterAsync(ct);
        if (cfg is null)
        {
            await configuracoes.GarantirAsync(ct);
            cfg = await configuracoes.ObterAsync(ct) ?? new Configuracao { Id = 1 };
        }
        return cfg;
    }
}
