using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using FarolMl.Domain;
using FarolMl.Api.Filters;
using FarolMl.Api.Middlewares;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Controllers.V1;

[ApiController]
[Route("api/v1/ads")]
public sealed class AdsController(IAdService service) : ControllerBase
{

    [HttpGet]
    public async Task<ListAdsResponseDto> List(
        [FromQuery(Name = "store_id")] Guid storeId,
        [FromQuery] string stage = "",
        [FromQuery] string search = "",
        [FromQuery] string sort = "",
        [FromQuery] int offset = 0,
        [FromQuery] int? limit = null,
        CancellationToken ct = default) =>
        await service.ListAsync(storeId, stage, search, sort,
            Math.Max(0, offset), limit, ct);

    [HttpGet("{id:guid}")]
    public async Task<AdResponseDto> Get(Guid id, CancellationToken ct) =>
        await service.GetAsync(id, ControllerUtil.AllowedStoreIds(this), ct);

    [HttpPost]
    public async Task<ActionResult<object>> Create(
        [FromBody] JsonElement body, CancellationToken ct)
    {
        var dto = ReadUpsert(body);
        if (dto.CompanyId == Guid.Empty)
            throw new AppException("A loja do anúncio é obrigatória.");
        var id = await service.CreateAsync(dto, ControllerUtil.AllowedStoreIds(this), ct);
        return CreatedAtAction(nameof(Get), new { id }, new { id });
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<object>> Update(
        Guid id, [FromBody] JsonElement body, CancellationToken ct)
    {
        await service.UpdateAsync(id, ReadUpsert(body), ControllerUtil.AllowedStoreIds(this), ct);
        return Ok(new { ok = true });
    }

    [HttpPatch("{id:guid}/stage")]
    public async Task<ActionResult<object>> ChangeStage(
        Guid id, [FromBody] JsonElement body, CancellationToken ct)
    {
        var stage = ControllerUtil.Str(body, "stage");
        if (string.IsNullOrWhiteSpace(stage))
            throw new AppException("Campo 'stage' é obrigatório.");
        if (stage is not ("fotos" or "cadastro" or "revisao" or "publicado" or "pausado" or "finalizado"))
            throw new AppException("Estágio inválido.");
        await service.ChangeStageAsync(id, stage, ControllerUtil.AllowedStoreIds(this), ct);
        return Ok(new { ok = true });
    }

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<object>> Delete(Guid id, CancellationToken ct)
    {
        await service.DeleteAsync(id, ControllerUtil.AllowedStoreIds(this), ct);
        return Ok(new { ok = true });
    }

    [HttpPost("seed-example")]
    [SeedOnly]
    public async Task<ActionResult<object>> SeedExample(
        [FromBody] JsonElement body, CancellationToken ct)
    {
        var companyId = ControllerUtil.Guid(body, "store_id");
        if (companyId == Guid.Empty) companyId = SeedIds.ExampleStoreId;
        var seeded = await service.SeedExampleAsync(companyId, ct);
        return Ok(new { seeded });
    }

    [HttpPost("seed-union-catalog")]
    [SeedOnly]
    public async Task<ActionResult<object>> SeedUnionCatalog(CancellationToken ct)
    {

        if (!ControllerUtil.IsPlatformAdmin(User))
            return ControllerUtil.PlatformAdminOnly(this);
        var (added, total) = await service.SeedUnionCatalog300Async(SeedIds.ExampleStoreId, ct);
        return Ok(new { added, total });
    }

    private static AdUpsertDto ReadUpsert(JsonElement body) => new()
    {
        CompanyId = ControllerUtil.Guid(body, "store_id"),
        Title = ControllerUtil.Str(body, "title"),
        PhotoKey = ControllerUtil.NullableGuid(body, "photo_key"),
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
