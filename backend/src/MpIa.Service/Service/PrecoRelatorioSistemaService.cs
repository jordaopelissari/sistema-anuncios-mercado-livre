using AutoMapper;
using MpIa.Repository;
using Microsoft.Extensions.Configuration;

namespace MpIa.Service;

/// <summary>Consulta por código, catálogo de preços e análise de preços.</summary>
public sealed class PrecoService(
    IAnuncioRepository anuncios,
    ICatalogoRepository catalogo,
    IMercadoLivreService ml,
    IMapper mapper)
{
    /// <summary>Faixa de preço "de acordo": ±12% do preço de mercado.</summary>
    private const decimal FaixaPercent = 12m;

    // ── lookupByCode: consulta simples por SKU ou código de barras ───────────
    // Sem análise de foto: a base de consulta devolve os dados e a foto só
    // preenche o anúncio.
    public async Task<LookupResponseDto> LookupByCodeAsync(
        string modo, string codigo, CancellationToken ct = default)
    {
        var item = await catalogo.BuscarAsync(modo, codigo.Trim(), ct);
        if (item is null) return new LookupResponseDto(false, null);
        return new LookupResponseDto(true, mapper.Map<CatalogProductDto>(item));
    }

    // ── seedPriceCatalog: garante preço de mercado p/ a análise ─────────────
    public async Task<(int Added, int Assigned, int Total)> SeedPriceCatalogAsync(
        string lojaId, CancellationToken ct = default)
    {
        var rows = await anuncios.PrecosAnaliseAsync(lojaId, ct);
        var atribuidos = 0;
        foreach (var row in rows.Where(r => r.PrecoMercado is null))
        {
            var (mercado, _) = await ml.CompararPrecoAsync(row.Id, row.Preco, null);
            await anuncios.DefinirPrecoMercadoAsync(row.Id, mercado, ct);
            atribuidos++;
        }
        return (0, atribuidos, rows.Count);
    }

    // ── getPriceAnalysis ─────────────────────────────────────────────────────
    public async Task<PriceAnalysisResponseDto> GetPriceAnalysisAsync(
        string lojaId, CancellationToken ct = default)
    {
        var rows = await anuncios.PrecosAnaliseAsync(lojaId, ct);
        var itens = new List<PriceAnalysisItemDto>();
        int ok = 0, acima = 0, abaixo = 0;
        foreach (var row in rows)
        {
            var preco = row.Preco;
            var (mercado, comparaveis) = await ml.CompararPrecoAsync(row.Id, preco, row.PrecoMercado);
            var min = Math.Round(mercado * (1 - FaixaPercent / 100m), 2);
            var max = Math.Round(mercado * (1 + FaixaPercent / 100m), 2);
            var status = preco > max ? "acima" : preco < min ? "abaixo" : "ok";
            if (status == "ok") ok++; else if (status == "acima") acima++; else abaixo++;
            var desvio = mercado == 0 ? 0m : Math.Round((preco - mercado) / mercado * 100m, 1);
            itens.Add(new PriceAnalysisItemDto(
                row.Id, row.Titulo, row.FotoKey, row.MlId,
                row.Estagio == "publicado",
                preco, mercado, min, max, comparaveis, desvio, status,
                row.MlSyncStatus, row.MlSyncMensagem));
        }
        return new PriceAnalysisResponseDto(itens, new PriceAnalysisSummaryDto(
            rows.Count, acima + abaixo, acima, abaixo, ok, rows.Count));
    }

    // ── applyPriceCorrections: no máx. 50 por vez (a tela manda até 5) ───────
    public async Task<IReadOnlyList<PriceCorrectionResultDto>> ApplyPriceCorrectionsAsync(
        IReadOnlyList<PriceCorrectionDto> correcoes, CancellationToken ct = default)
    {
        if (correcoes.Count is < 1 or > 50)
            throw new AppException("Envie de 1 a 50 correções por vez.");
        var resultados = new List<PriceCorrectionResultDto>();
        foreach (var c in correcoes)
        {
            var ad = await anuncios.ObterAsync(c.Id, ct);
            if (ad is null) continue;
            // A correção tenta republicar no ML (simulado): guarda o retorno.
            var pub = await ml.PublicarAsync(ad.Titulo, c.Price);
            await anuncios.DefinirPrecoAsync(
                c.Id, c.Price,
                pub.Atualizado ? "sincronizado" : "falhou",
                pub.Mensagem, DateTime.UtcNow, ct);
            resultados.Add(new PriceCorrectionResultDto(c.Id, pub.Atualizado, pub.Mensagem));
        }
        return resultados;
    }
}

/// <summary>Relatórios paginados e republicação em massa.</summary>
public sealed class RelatorioService(
    IAnuncioRepository anuncios,
    IConfiguracaoRepository configuracoes,
    IMapper mapper,
    CacheService cache)
{
    public async Task<ReportResponseDto> GetReportAdsAsync(
        string lojaId, string report, string? sort,
        int offset, int limit, CancellationToken ct = default)
    {
        var (rows, total) = await anuncios.RelatorioAsync(lojaId, report, sort, offset, limit, ct);
        return new ReportResponseDto(mapper.Map<IReadOnlyList<AnuncioDto>>(rows), total);
    }

    public async Task<ReportResponseDto> GetRepublishQueueAsync(
        string lojaId, string? sort, int offset, int limit, CancellationToken ct = default)
    {
        var (rows, total) = await anuncios.FilaRepublicacaoAsync(lojaId, sort, offset, limit, ct);
        return new ReportResponseDto(mapper.Map<IReadOnlyList<AnuncioDto>>(rows), total);
    }

    public Task<long> GetRepublishCountAsync(string lojaId, CancellationToken ct = default) =>
        cache.ObterOuCriarAsync(
            CacheService.ChaveContagemRepublicacao(lojaId),
            () => anuncios.ContarRepublicacaoAsync(lojaId, ct),
            TimeSpan.FromSeconds(60), ct);

    /// <summary>
    /// Republicação em massa com a nova identidade visual: os anúncios
    /// publicados da loja que o usuário selecionou na fila são recarimbados
    /// com o estado ATUAL da identidade (versão + interruptor) e a
    /// republicação fica REGISTRADA em cada anúncio
    /// (template_republicado_em). A republicação no Mercado Livre em si é
    /// simulada no MVP. Anúncios que não estão desatualizados — ou não são
    /// da loja — são pulados e relatados um a um.
    /// </summary>
    public async Task<RepublishResponseDto> RepublishAdsWithNewIdentityAsync(
        string lojaId, IReadOnlyList<int> ids, CancellationToken ct = default)
    {
        if (ids.Count is < 1 or > 500)
            throw new AppException("Envie de 1 a 500 anúncios por vez.");
        var cfg = await configuracoes.ObterAsync(ct) ?? new Domain.Configuracao { Id = 1 };
        var resultados = await anuncios.RepublicarLoteAsync(
            lojaId, ids, cfg.TemplateVersao, cfg.TemplateAtivo, DateTime.UtcNow, ct);
        await cache.InvalidarAsync(CacheService.ChaveContagemRepublicacao(lojaId), ct);
        return new RepublishResponseDto(
            mapper.Map<IReadOnlyList<RepublishItemDto>>(resultados),
            resultados.Count(r => r.Republicado),
            cfg.TemplateVersao);
    }
}

/// <summary>Status da plataforma (tela de integração) e contagens.</summary>
public sealed class SistemaService(
    ISistemaRepository sistema,
    IMapper mapper,
    IConfiguration config,
    CacheService cache)
{
    public IntegrationDto GetIntegration() => new(
        config["Api:BaseUrl"] ?? "http://localhost:5080",
        (config["Keycloak:Url"] ?? "http://localhost:8080") + "/realms/" + (config["Keycloak:Realm"] ?? "MP-IA"),
        cache.RedisAtivo,
        "real");

    public async Task<StatusResponseDto> GetStatusAsync(CancellationToken ct = default)
    {
        StatusStepDto passo(string key, string label, string status, string detail) =>
            new(key, label, status, detail);
        var contagens = await sistema.ContagensAsync(ct);
        return new StatusResponseDto("real",
        [
            passo("banco", "PostgreSQL conectado", "ok",
                $"Dapper + stored procedures — {contagens.Anuncios} anúncios, {contagens.Lojas} lojas."),
            passo("auth", "Autenticação", "ok",
                "Bearer JWT do Keycloak (realm MP-IA); a página de login é a do Keycloak, com redefinição de senha por e-mail."),
            passo("antiforgery", "Antiforgery", "ok",
                "Token real em GET /antiforgery/token (cookie + header X-XSRF-TOKEN), validado em toda escrita."),
            passo("cache", "Cache", cache.RedisAtivo ? "ok" : "pulado",
                cache.RedisAtivo
                    ? "Redis conectado — configurações, lojas e contagens cacheadas (pronto para Kubernetes)."
                    : "Redis não configurado — cache em memória do processo."),
            passo("mercado_livre", "Mercado Livre", "mock",
                "Publicação e comparáveis simulados no backend (IMercadoLivreService)."),
            passo("ia", "IA de catalogação", "mock",
                "Identificação simulada pela base de consulta (IIaCatalogacaoService)."),
        ]);
    }

    public async Task<ContagensDto> ContagensAsync(CancellationToken ct = default)
    {
        var c = await sistema.ContagensAsync(ct);
        return mapper.Map<ContagensDto>(c);
    }

    public async Task<(int Stores, int Users, int Ads)> SeedPlatformAsync(CancellationToken ct = default)
    {
        // A plataforma é semeada pelo seed.sql na subida do banco
        // (banco vazio) — esta operação só devolve as contagens atuais.
        var c = await sistema.ContagensAsync(ct);
        return ((int)c.Lojas, (int)c.Usuarios, (int)c.Anuncios);
    }
}
