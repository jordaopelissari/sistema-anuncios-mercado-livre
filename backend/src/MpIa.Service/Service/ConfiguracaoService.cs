using MpIa.Domain;
using MpIa.Repository;

namespace MpIa.Service;

/// <summary>Configurações globais + limites por loja.</summary>
public sealed class ConfiguracaoService(
    IConfiguracaoRepository configuracoes,
    ILojaRepository lojas,
    CacheService cache)
{
    public async Task<SettingsDto> ObterAsync(string? lojaId, CancellationToken ct = default)
    {
        var cfg = await cache.ObterOuCriarAsync(CacheService.ChaveConfiguracoes, async () =>
        {
            var atual = await configuracoes.ObterAsync(ct);
            if (atual is null)
            {
                await configuracoes.GarantirAsync(ct);
                atual = await configuracoes.ObterAsync(ct) ?? new Configuracao { Id = 1 };
            }
            return atual;
        }, TimeSpan.FromMinutes(10), ct);

        var loja = lojaId is null ? null : await lojas.ObterAsync(lojaId, ct);
        return new SettingsDto(
            cfg.CampoInicialCadastro,
            cfg.Aparencia,
            new AdTemplateDto(cfg.TemplateAtivo, cfg.TemplateHtml ?? "", cfg.TemplateVersao),
            cfg.TaxaVendaPercent,
            loja?.LimiteFotosPorAnuncio ?? 50,
            loja?.LimiteMaximoFotos ?? 50,
            loja?.IndiceConfiancaIa ?? 0.65,
            new PaginationDto(
                cfg.ItensPorPagina,
                cfg.ItensPorPaginaPrecos,
                cfg.ItensPorPaginaRelatorios,
                cfg.ItensPorPaginaRepublicacao));
    }

    public async Task<UpdateSettingsResponseDto> AtualizarAsync(
        UpdateSettingsDto dto, CancellationToken ct = default)
    {
        var cfg = await configuracoes.ObterAsync(ct);
        if (cfg is null)
        {
            await configuracoes.GarantirAsync(ct);
            cfg = await configuracoes.ObterAsync(ct) ?? new Configuracao { Id = 1 };
        }
        var templateMudou = false;
        var e = dto.CamposEnviados;

        if (e.Contains("cadastro_start_field") && dto.CadastroStartField is not null)
            cfg.CampoInicialCadastro = dto.CadastroStartField;
        if (e.Contains("appearance") && dto.Appearance is not null)
            cfg.Aparencia = dto.Appearance;
        if (e.Contains("page_size") && dto.PageSize is 10 or 20 or 50)
            cfg.ItensPorPagina = dto.PageSize.Value;
        if (e.Contains("price_page_size") && dto.PricePageSize is 5 or 10 or 15)
            cfg.ItensPorPaginaPrecos = dto.PricePageSize.Value;
        if (e.Contains("report_page_size") && dto.ReportPageSize is 10 or 20 or 50)
            cfg.ItensPorPaginaRelatorios = dto.ReportPageSize.Value;
        if (e.Contains("republish_page_size") && dto.RepublishPageSize is 10 or 20 or 50)
            cfg.ItensPorPaginaRepublicacao = dto.RepublishPageSize.Value;
        if (e.Contains("sales_fee_percent") && dto.SalesFeePercent is not null)
            cfg.TaxaVendaPercent = dto.SalesFeePercent.Value;

        // Identidade visual: quem valida se MUDOU é o backend. Mudou (HTML ou
        // o interruptor) → sobe a versão e a resposta avisa: os anúncios já
        // publicados ficam marcados como desatualizados (template_outdated).
        if (e.Contains("ad_template_enabled") && dto.AdTemplateEnabled is not null
            && dto.AdTemplateEnabled.Value != cfg.TemplateAtivo)
        {
            cfg.TemplateAtivo = dto.AdTemplateEnabled.Value;
            templateMudou = true;
        }
        if (e.Contains("ad_template_html") && dto.AdTemplateHtml != cfg.TemplateHtml)
        {
            cfg.TemplateHtml = dto.AdTemplateHtml;
            templateMudou = true;
        }
        if (templateMudou) cfg.TemplateVersao++;

        if (e.Contains("store_id") && !string.IsNullOrEmpty(dto.StoreId))
        {
            var loja = await lojas.ObterAsync(dto.StoreId, ct)
                ?? throw new AppException($"Loja '{dto.StoreId}' não encontrada.");
            if (e.Contains("photo_limit_per_ad") && dto.PhotoLimitPerAd is not null)
                loja.LimiteFotosPorAnuncio = Math.Min(dto.PhotoLimitPerAd.Value, loja.LimiteMaximoFotos);
            if (e.Contains("photo_limit_max") && dto.PhotoLimitMax is not null)
                loja.LimiteMaximoFotos = dto.PhotoLimitMax.Value;
            if (e.Contains("ai_confidence_threshold") && dto.AiConfidenceThreshold is not null)
                loja.IndiceConfiancaIa = dto.AiConfidenceThreshold.Value;
            loja.AtualizadoEm = DateTime.UtcNow;
            await lojas.AtualizarAsync(loja, ct);
            await cache.InvalidarAsync(CacheService.ChaveLojas, ct);
            await cache.InvalidarAsync(CacheService.ChaveBanner(loja.Id), ct);
        }
        cfg.AtualizadoEm = DateTime.UtcNow;
        await configuracoes.AtualizarAsync(cfg, ct);
        await cache.InvalidarAsync(CacheService.ChaveConfiguracoes, ct);
        if (templateMudou && dto.StoreId is not null)
            await cache.InvalidarAsync(CacheService.ChaveContagemRepublicacao(dto.StoreId), ct);
        return new UpdateSettingsResponseDto(true, templateMudou, cfg.TemplateVersao);
    }
}
