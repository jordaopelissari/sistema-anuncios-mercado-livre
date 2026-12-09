using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using MpIa.Repository;
using MpIa.Service;

namespace MpIa.Api.Api.Controllers;

/// <summary>Configurações globais (campo inicial, aparência, identidade
/// visual, taxa de vendas e as quatro paginações).</summary>
[ApiController]
[Route("api/configuracoes")]
public sealed class ConfiguracoesController(ConfiguracaoService servico) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<object>> Obter(
        [FromQuery] string? storeId, CancellationToken ct)
    {
        var settings = await servico.ObterAsync(storeId, ct);
        return Ok(new { settings });
    }

    [HttpPut]
    public async Task<UpdateSettingsResponseDto> Atualizar(
        [FromBody] JsonElement corpo, CancellationToken ct)
    {
        var dto = new UpdateSettingsDto
        {
            CadastroStartField = ControllerUtil.Str(corpo, "cadastro_start_field"),
            Appearance = ControllerUtil.Str(corpo, "appearance"),
            PageSize = ControllerUtil.Int(corpo, "page_size"),
            PricePageSize = ControllerUtil.Int(corpo, "price_page_size"),
            ReportPageSize = ControllerUtil.Int(corpo, "report_page_size"),
            RepublishPageSize = ControllerUtil.Int(corpo, "republish_page_size"),
            SalesFeePercent = ControllerUtil.Dec(corpo, "sales_fee_percent"),
            AdTemplateEnabled = ControllerUtil.Bool(corpo, "ad_template_enabled"),
            AdTemplateHtml = ControllerUtil.Str(corpo, "ad_template_html"),
            StoreId = ControllerUtil.Str(corpo, "store_id"),
            PhotoLimitPerAd = ControllerUtil.Int(corpo, "photo_limit_per_ad"),
            PhotoLimitMax = ControllerUtil.Int(corpo, "photo_limit_max"),
            AiConfidenceThreshold = ControllerUtil.Double(corpo, "ai_confidence_threshold"),
            CamposEnviados = ControllerUtil.CamposPresentes(corpo),
        };
        return await servico.AtualizarAsync(dto, ct);
    }
}

/// <summary>Preços: análise, correções e lookup por código.</summary>
[ApiController]
public sealed class PrecosController(PrecoService servico) : ControllerBase
{
    [HttpGet("api/precos/analise")]
    public async Task<PriceAnalysisResponseDto> Analise(
        [FromQuery] string storeId, CancellationToken ct) =>
        await servico.GetPriceAnalysisAsync(storeId, ct);

    [HttpPost("api/precos/correcoes")]
    public async Task<ActionResult<object>> Correcoes(
        [FromBody] JsonElement corpo, CancellationToken ct)
    {
        if (!corpo.TryGetProperty("corrections", out var lista)
            || lista.ValueKind != JsonValueKind.Array)
            throw new AppException("Nenhuma correção enviada.");
        var correcoes = lista.EnumerateArray().Select(c => new PriceCorrectionDto(
            c.GetProperty("id").GetInt32(),
            c.GetProperty("price").GetDecimal())).ToList();
        var results = await servico.ApplyPriceCorrectionsAsync(correcoes, ct);
        return Ok(new { results });
    }

    [HttpPost("api/precos/catalogo/seed")]
    public async Task<ActionResult<object>> SeedCatalogo(
        [FromBody] JsonElement corpo, CancellationToken ct)
    {
        var lojaId = ControllerUtil.Str(corpo, "store_id")
            ?? throw new AppException("Campo 'storeId' é obrigatório.");
        var (added, assigned, total) = await servico.SeedPriceCatalogAsync(lojaId, ct);
        return Ok(new { added, assigned, total });
    }

    [HttpGet("api/catalogo/lookup")]
    public async Task<LookupResponseDto> Lookup(
        [FromQuery] string mode, [FromQuery] string code, CancellationToken ct) =>
        await servico.LookupByCodeAsync(mode, code, ct);
}

/// <summary>Relatórios paginados e republicação em massa.</summary>
[ApiController]
public sealed class RelatoriosController(RelatorioService servico) : ControllerBase
{
    /// <summary>
    /// UMA página de UM relatório de UMA loja (abertos, publicados,
    /// pausados, finalizados, vendas), paginada no servidor com
    /// offset + limit. A exportação para PDF/Excel chama esta mesma rota
    /// com offset 0 e um limit que cobre o relatório inteiro — a
    /// exportação leva SEMPRE tudo, nunca só a página na tela.
    /// </summary>
    [HttpGet("api/relatorios")]
    public async Task<ReportResponseDto> Relatorio(
        [FromQuery] string storeId,
        [FromQuery] string report,
        [FromQuery] string? sort,
        [FromQuery] int offset = 0,
        [FromQuery] int limit = 10,
        CancellationToken ct = default) =>
        await servico.GetReportAdsAsync(storeId, report, sort,
            Math.Clamp(offset, 0, 100000), Math.Clamp(limit, 1, 1000), ct);

    [HttpGet("api/republicar/fila")]
    public async Task<ReportResponseDto> Fila(
        [FromQuery] string storeId,
        [FromQuery] string? sort,
        [FromQuery] int offset = 0,
        [FromQuery] int limit = 10,
        CancellationToken ct = default) =>
        await servico.GetRepublishQueueAsync(storeId, sort,
            Math.Clamp(offset, 0, 100000), Math.Clamp(limit, 1, 1000), ct);

    [HttpGet("api/republicar/contagem")]
    public async Task<ActionResult<object>> Contagem(
        [FromQuery] string storeId, CancellationToken ct)
    {
        var count = await servico.GetRepublishCountAsync(storeId, ct);
        return Ok(new { count });
    }

    [HttpPost("api/republicar")]
    public async Task<RepublishResponseDto> Republicar(
        [FromBody] JsonElement corpo, CancellationToken ct)
    {
        var lojaId = ControllerUtil.Str(corpo, "store_id")
            ?? throw new AppException("Campo 'storeId' é obrigatório.");
        if (!corpo.TryGetProperty("ids", out var lista)
            || lista.ValueKind != JsonValueKind.Array)
            throw new AppException("Nenhum anúncio enviado.");
        var ids = lista.EnumerateArray().Select(e => e.GetInt32()).ToList();
        return await servico.RepublishAdsWithNewIdentityAsync(lojaId, ids, ct);
    }
}

/// <summary>Status da plataforma (tela de integração) e contagens.</summary>
[ApiController]
[Route("api/sistema")]
public sealed class SistemaController(SistemaService servico) : ControllerBase
{
    /// <summary>Configuração do ambiente: base URL da API, Keycloak e cache.</summary>
    [HttpGet("integracao")]
    public IntegrationDto Integracao() => servico.GetIntegration();

    /// <summary>Diálogo de saúde: banco, auth, antiforgery, cache, ML e IA.</summary>
    [HttpGet("status")]
    public async Task<StatusResponseDto> Status(CancellationToken ct) =>
        await servico.GetStatusAsync(ct);

    [HttpGet("contagens")]
    public async Task<ContagensDto> Contagens(CancellationToken ct) =>
        await servico.ContagensAsync(ct);

    /// <summary>Contagens atuais da plataforma (o seed roda na subida do banco).</summary>
    [HttpGet("seed-plataforma")]
    public async Task<ActionResult<object>> SeedPlataforma(CancellationToken ct)
    {
        var (stores, users, ads) = await servico.SeedPlatformAsync(ct);
        return Ok(new { stores, users, ads });
    }
}

/// <summary>Arquivos que o BACKEND envia (logo do banner, fotos de exemplo).
/// O front nunca grava arquivo — é público de propósito, como as imagens
/// de um site.</summary>
[ApiController]
[Route("api/arquivos")]
public sealed class ArquivosController(IArquivoRepository arquivos) : ControllerBase
{
    [HttpGet("{**key}")]
    [Microsoft.AspNetCore.Authorization.AllowAnonymous]
    public async Task<IActionResult> Obter(string key, CancellationToken ct)
    {
        var arq = await arquivos.ObterAsync(key, ct);
        if (arq is null) return NotFound();
        var bytes = Convert.FromBase64String(arq.ConteudoBase64);
        return File(bytes, arq.MimeType);
    }
}

/// <summary>IA de catalogação (identificação por foto/SKU).</summary>
[ApiController]
[Route("api/ia")]
public sealed class IaController(IIaCatalogacaoService ia) : ControllerBase
{
    [HttpPost("identificar")]
    public async Task<IdentifyResponseDto> Identificar(
        [FromBody] JsonElement corpo, CancellationToken ct)
    {
        var fotoKey = ControllerUtil.Str(corpo, "foto_key");
        var sku = ControllerUtil.Str(corpo, "sku");
        var r = await ia.IdentificarAsync(fotoKey, sku);
        return new IdentifyResponseDto(
            r.Titulo, r.Confianca, r.PrecisaSegundaOpiniao,
            r.PartNumber, r.Oem, r.Observacao);
    }
}
