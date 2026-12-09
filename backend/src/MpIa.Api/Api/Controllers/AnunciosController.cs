using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using MpIa.Service;

namespace MpIa.Api.Api.Controllers;

/// <summary>Anúncios: listagem paginada de cards, CRUD e o funil de estágios.</summary>
[ApiController]
[Route("api/anuncios")]
public sealed class AnunciosController(AnuncioService servico) : ControllerBase
{
    /// <summary>
    /// A lista de cards do painel — que É a lista de publicações. PAGINADA
    /// no servidor: com offset/limit devolve SÓ aquela página (10, 20 ou
    /// 50), com etapa, busca E ordenação aplicadas ANTES do corte.
    /// counts traz as contagens por etapa e total o total da loja;
    /// filtered_total é quantos casam com etapa/busca.
    /// </summary>
    [HttpGet]
    public async Task<ListAdsResponseDto> Listar(
        [FromQuery] string storeId,
        [FromQuery] string? stage,
        [FromQuery] string? search,
        [FromQuery] string? sort,
        [FromQuery] int offset = 0,
        [FromQuery] int? limit = null,
        CancellationToken ct = default) =>
        await servico.ListarAsync(storeId, stage, search, sort,
            Math.Max(0, offset), limit, ct);

    [HttpGet("{id:int}")]
    public async Task<AnuncioDto> Obter(int id, CancellationToken ct) =>
        await servico.ObterAsync(id, ct);

    [HttpPost]
    public async Task<ActionResult<object>> Criar(
        [FromBody] JsonElement corpo, CancellationToken ct)
    {
        var dto = LerUpsert(corpo);
        if (dto.StoreId is null)
            throw new AppException("A loja do anúncio é obrigatória.");
        var id = await servico.CriarAsync(dto, ct);
        return CreatedAtAction(nameof(Obter), new { id }, new { id });
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<object>> Atualizar(
        int id, [FromBody] JsonElement corpo, CancellationToken ct)
    {
        await servico.AtualizarAsync(id, LerUpsert(corpo), ct);
        return Ok(new { ok = true });
    }

    /// <summary>Muda o estágio (o funil). Publicar carimba a identidade
    /// atual e pede o MLB ao Mercado Livre (simulado).</summary>
    [HttpPatch("{id:int}/estagio")]
    public async Task<ActionResult<object>> MudarEstagio(
        int id, [FromBody] JsonElement corpo, CancellationToken ct)
    {
        var estagio = ControllerUtil.Str(corpo, "stage")
            ?? throw new AppException("Campo 'stage' é obrigatório.");
        if (estagio is not ("fotos" or "cadastro" or "revisao" or "publicado" or "pausado" or "finalizado"))
            throw new AppException($"Estágio '{estagio}' inválido.");
        await servico.MudarEstagioAsync(id, estagio, ct);
        return Ok(new { ok = true });
    }

    [HttpDelete("{id:int}")]
    public async Task<ActionResult<object>> Excluir(int id, CancellationToken ct)
    {
        await servico.ExcluirAsync(id, ct);
        return Ok(new { ok = true });
    }

    /// <summary>Semeia 2 anúncios de exemplo quando a loja está vazia.</summary>
    [HttpPost("seed-exemplo")]
    public async Task<ActionResult<object>> SeedExemplo(
        [FromBody] JsonElement corpo, CancellationToken ct)
    {
        var lojaId = ControllerUtil.Str(corpo, "store_id") ?? "uniao";
        var seeded = await servico.SeedExemploAsync(lojaId, ct);
        return Ok(new { seeded });
    }

    /// <summary>Completa a União até 300 anúncios (catálogo CAT-, idempotente).</summary>
    [HttpPost("seed-catalogo-uniao")]
    public async Task<ActionResult<object>> SeedCatalogoUniao(CancellationToken ct)
    {
        var (added, total) = await servico.SeedCatalogoUniao300Async(ct);
        return Ok(new { added, total });
    }

    private static AnuncioUpsertDto LerUpsert(JsonElement corpo) => new()
    {
        StoreId = ControllerUtil.Str(corpo, "store_id"),
        Title = ControllerUtil.Str(corpo, "title"),
        PhotoKey = ControllerUtil.Str(corpo, "photo_key"),
        Price = ControllerUtil.Dec(corpo, "price"),
        Stock = ControllerUtil.Int(corpo, "stock"),
        Sku = ControllerUtil.Str(corpo, "sku"),
        Barcode = ControllerUtil.Str(corpo, "barcode"),
        PartNumber = ControllerUtil.Str(corpo, "part_number"),
        OemCode = ControllerUtil.Str(corpo, "oem_code"),
        MlId = ControllerUtil.Str(corpo, "ml_id"),
        Stage = ControllerUtil.Str(corpo, "stage"),
        Notes = ControllerUtil.Str(corpo, "notes"),
        CamposEnviados = ControllerUtil.CamposPresentes(corpo),
    };
}
