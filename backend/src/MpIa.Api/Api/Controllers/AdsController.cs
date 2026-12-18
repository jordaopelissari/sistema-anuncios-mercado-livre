using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using MpIa.Domain;

namespace MpIa.Api.Api.Controllers;

/// <summary>Ads: paginated card list, CRUD and the stage funnel.</summary>
[ApiController]
[Route("api/ads")]
public sealed class AdsController(IAdService service) : ControllerBase
{
    /// <summary>
    /// The panel card list — which IS the publications list. Server-side
    /// PAGINATED: offset/limit returns ONLY that page (10, 20 or 50),
    /// with stage, search AND sorting applied BEFORE the cut.
    /// counts carries the per-stage counts and total the company total;
    /// filtered_total is how many match stage/search.
    /// </summary>
    [HttpGet]
    public async Task<ListAdsResponseDto> List(
        [FromQuery] string storeId,
        [FromQuery] string stage = "",
        [FromQuery] string search = "",
        [FromQuery] string sort = "",
        [FromQuery] int offset = 0,
        [FromQuery] int? limit = null,
        CancellationToken ct = default) =>
        await service.ListAsync(storeId, stage, search, sort,
            Math.Max(0, offset), limit, ct);

    [HttpGet("{id:int}")]
    public async Task<AdDto> Get(int id, CancellationToken ct) =>
        await service.GetAsync(id, ct);

    [HttpPost]
    public async Task<ActionResult<object>> Create(
        [FromBody] JsonElement body, CancellationToken ct)
    {
        var dto = ReadUpsert(body);
        if (string.IsNullOrWhiteSpace(dto.CompanyId))
            throw new AppException("A loja do anúncio é obrigatória.");
        var id = await service.CreateAsync(dto, ct);
        return CreatedAtAction(nameof(Get), new { id }, new { id });
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<object>> Update(
        int id, [FromBody] JsonElement body, CancellationToken ct)
    {
        await service.UpdateAsync(id, ReadUpsert(body), ct);
        return Ok(new { ok = true });
    }

    /// <summary>Changes the stage (the funnel). Publishing stamps the
    /// current identity and asks Mercado Livre for the MLB (simulated).</summary>
    [HttpPatch("{id:int}/stage")]
    public async Task<ActionResult<object>> ChangeStage(
        int id, [FromBody] JsonElement body, CancellationToken ct)
    {
        var stage = ControllerUtil.Str(body, "stage");
        if (string.IsNullOrWhiteSpace(stage))
            throw new AppException("Campo 'stage' é obrigatório.");
        if (stage is not ("fotos" or "cadastro" or "revisao" or "publicado" or "pausado" or "finalizado"))
            throw new AppException($"Estágio '{stage}' inválido.");
        await service.ChangeStageAsync(id, stage, ct);
        return Ok(new { ok = true });
    }

    [HttpDelete("{id:int}")]
    public async Task<ActionResult<object>> Delete(int id, CancellationToken ct)
    {
        await service.DeleteAsync(id, ct);
        return Ok(new { ok = true });
    }

    /// <summary>Seeds 2 example ads when the company is empty.</summary>
    [HttpPost("seed-example")]
    public async Task<ActionResult<object>> SeedExample(
        [FromBody] JsonElement body, CancellationToken ct)
    {
        var companyId = ControllerUtil.Str(body, "store_id");
        if (string.IsNullOrWhiteSpace(companyId)) companyId = "uniao";
        var seeded = await service.SeedExampleAsync(companyId, ct);
        return Ok(new { seeded });
    }

    /// <summary>Completes União up to 300 ads (CAT- catalog, idempotent).</summary>
    [HttpPost("seed-union-catalog")]
    public async Task<ActionResult<object>> SeedUnionCatalog(CancellationToken ct)
    {
        // Demo-data seeding of a named store is platform-internal.
        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        var (added, total) = await service.SeedUnionCatalog300Async(ct);
        return Ok(new { added, total });
    }

    private static AdUpsertDto ReadUpsert(JsonElement body) => new()
    {
        CompanyId = ControllerUtil.Str(body, "store_id"),
        Title = ControllerUtil.Str(body, "title"),
        PhotoKey = ControllerUtil.Str(body, "photo_key"),
        Price = ControllerUtil.Dec(body, "price"),
        Stock = ControllerUtil.Int(body, "stock"),
        Sku = ControllerUtil.Str(body, "sku"),
        Barcode = ControllerUtil.Str(body, "barcode"),
        PartNumber = ControllerUtil.Str(body, "part_number"),
        OemCode = ControllerUtil.Str(body, "oem_code"),
        MlId = ControllerUtil.Str(body, "ml_id"),
        Stage = ControllerUtil.Str(body, "stage"),
        Notes = ControllerUtil.Str(body, "notes"),
        Condition = ControllerUtil.Str(body, "condition"),
        CatalogProductId = ControllerUtil.Str(body, "catalog_product_id"),
        CatalogListing = ControllerUtil.Bool(body, "catalog_listing"),
        SentFields = ControllerUtil.PresentFields(body),
    };
}
