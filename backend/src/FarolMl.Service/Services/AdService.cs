using AutoMapper;
using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.Services;

public sealed class AdService(
    IAdRepository ads,
    ISettingsRepository settings,
    IMapper mapper,
    IMercadoLivreIntegrationService integration,
    IMercadoLivreConnectionService connection,
    IMercadoLivreOutboxService outbox,
    IMlConnectionRepository connections,
    ICacheService cache) : IAdService
{
    public async Task<ListAdsResponseDto> ListAsync(
        Guid companyId, string stage, string search, string sort,
        int offset, int? limit, CancellationToken ct = default)
    {
        var (rows, counts) = await ads.ListAsync(
            companyId, stage, search, sort, offset, limit, ct);
        return new ListAdsResponseDto(
            mapper.Map<IReadOnlyList<AdResponseDto>>(rows),
            new Dictionary<string, long>
            {
                ["fotos"] = counts.Photos,
                ["cadastro"] = counts.Registration,
                ["revisao"] = counts.Review,
                ["publicado"] = counts.Published,
                ["pausado"] = counts.Paused,
                ["finalizado"] = counts.Finished,
            },
            counts.Total,
            counts.Filtered,
            offset,
            limit ?? counts.Filtered);
    }

    public async Task<AdResponseDto> GetAsync(
        Guid id, IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default)
    {
        var ad = await GetOwnedAsync(id, allowedStoreIds, ct);
        return mapper.Map<AdResponseDto>(ad);
    }

    private async Task<AdDto> GetOwnedAsync(
        Guid id, IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct)
    {
        var ad = await ads.GetAsync(id, ct);
        if (ad is null
            || (allowedStoreIds is not null
                && !allowedStoreIds.Contains(ad.CompanyId)))
            throw new AppException(
                "Anúncio não encontrado.", "not_found", 404);
        return ad;
    }

    private static void EnsureStoreAllowed(
        Guid companyId, IReadOnlyCollection<Guid>? allowedStoreIds)
    {
        if (allowedStoreIds is not null
            && !allowedStoreIds.Contains(companyId))
            throw new AppException(
                "Anúncio não encontrado.", "not_found", 404);
    }

    public async Task<Guid> CreateAsync(
        AdUpsertDto dto, IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Title))
            throw new AppException("O título do anúncio é obrigatório.");
        if (dto.CompanyId == Guid.Empty)
            throw new AppException("A loja do anúncio é obrigatória.");
        EnsureStoreAllowed(dto.CompanyId, allowedStoreIds);
        var now = DateTime.UtcNow;
        var ad = new AdDto
        {
            CompanyId = dto.CompanyId,
            CreatedAt = now,
            UpdatedAt = now,
        };
        ApplyFields(ad, dto);
        ad.MlId = "";
        if (ad.Stage is "publicado" or "pausado") ad.Stage = "revisao";
        ValidatePriceAndStock(ad);
        var id = await ads.CreateAsync(ad, ct);
        await cache.InvalidateAsync(CacheService.RepublishCountKey(dto.CompanyId), ct);
        return id;
    }

    public async Task UpdateAsync(
        Guid id, AdUpsertDto dto,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default)
    {
        var ad = await GetOwnedAsync(id, allowedStoreIds, ct);
        var mlId = ad.MlId;
        var stage = ad.Stage;
        ApplyFields(ad, dto);
        ad.MlId = mlId;
        if (ad.Stage is "publicado" or "pausado") ad.Stage = stage;
        ValidatePriceAndStock(ad);
        await ads.UpdateAsync(ad, ct);
        await cache.InvalidateAsync(CacheService.RepublishCountKey(ad.CompanyId), ct);
    }

    private static void ValidatePriceAndStock(AdDto ad, bool publishing = false)
    {
        if (ad.Price is <= 0)
            throw new AppException(
                "Informe um preço maior que zero para publicar.");
        if (ad.Stock is < 0)
            throw new AppException(
                "Informe um estoque de pelo menos 1 para publicar.");
        if (publishing || ad.Stage == "publicado")
        {
            if (ad.Price is null)
                throw new AppException(
                    "Informe um preço maior que zero para publicar.");
            if (ad.Stock is null or < 1)
                throw new AppException(
                    "Informe um estoque de pelo menos 1 para publicar.");
        }
    }

    private static void ApplyFields(AdDto ad, AdUpsertDto dto)
    {
        var sent = dto.SentFields;
        if (sent.Contains("title")) ad.Title = dto.Title;
        if (sent.Contains("photo_key")) ad.PhotoKey = dto.PhotoKey;
        if (sent.Contains("price")) ad.Price = dto.Price;
        if (sent.Contains("stock")) ad.Stock = dto.Stock;
        if (sent.Contains("sku")) ad.Sku = dto.Sku;
        if (sent.Contains("barcode")) ad.Barcode = dto.Barcode;
        if (sent.Contains("part_number")) ad.PartNumber = dto.PartNumber;
        if (sent.Contains("oem_code")) ad.OemCode = dto.OemCode;
        if (sent.Contains("ml_id")) ad.MlId = dto.MlId;
        if (sent.Contains("stage")) ad.Stage = dto.Stage;
        if (sent.Contains("notes")) ad.Notes = dto.Notes;
        if (sent.Contains("condition")) ad.Condition = dto.Condition;
        if (sent.Contains("catalog_product_id"))
            ad.CatalogProductId = dto.CatalogProductId;
        if (sent.Contains("catalog_listing"))
            ad.CatalogListing = dto.CatalogListing ?? false;
        ad.UpdatedAt = DateTime.UtcNow;
    }

    public async Task ChangeStageAsync(
        Guid id, string stage,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default)
    {
        var ad = await GetOwnedAsync(id, allowedStoreIds, ct);

        if (stage == "publicado")
        {
            ValidatePriceAndStock(ad, publishing: true);
            var cfg = await GetSettingsAsync(ct);
            ad.TemplateVersion = cfg.TemplateVersion;
            ad.TemplateActive = cfg.TemplateActive;

            if (integration.IsLocal
                && await connections.GetConnectionAsync(ad.CompanyId, ct)
                    is { Status: "connected" })
                throw new AppException(
                    "Integração local/mock ativa com loja conectada ao " +
                    "Mercado Livre real: publicação recusada para não " +
                    "gerar anúncio falso.");
            if (!integration.IsLocal
                && !await connection.IsConnectedAsync(ad.CompanyId, ct))
                throw new AppException(
                    "Loja não conectada ao Mercado Livre: conecte pela " +
                    "tela de conexão antes de publicar.");
            ad.Stage = stage;
            ad.MlSyncStatus = "pendente";
            ad.MlSyncMessage =
                "Publicação registrada e aguardando sincronização.";
            ad.UpdatedAt = DateTime.UtcNow;
            await outbox.EnqueuePublishAdAsync(ad, ct);
        }
        if (stage == "pausado" && !integration.IsLocal
            && ad.MlId.Length > 0
            && await connection.IsConnectedAsync(ad.CompanyId, ct))
        {
            await outbox.EnqueuePauseAdAsync(
                ad.CompanyId, ad.Id, ad.MlId, ct);
            ad.MlSyncStatus = "pendente";
            ad.MlSyncMessage =
                "Pausa registrada e aguardando sincronização.";
        }
        ad.Stage = stage;
        ad.UpdatedAt = DateTime.UtcNow;
        await ads.UpdateAsync(ad, ct);
        await cache.InvalidateAsync(CacheService.RepublishCountKey(ad.CompanyId), ct);
    }

    public async Task DeleteAsync(
        Guid id, IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default)
    {
        var ad = await GetOwnedAsync(id, allowedStoreIds, ct);
        await ads.DeleteAsync(id, ad.CompanyId, ct);
        await cache.InvalidateAsync(
            CacheService.RepublishCountKey(ad.CompanyId), ct);
    }

    public async Task<int> SeedExampleAsync(Guid companyId, CancellationToken ct = default)
    {

        if (!integration.IsLocal) return 0;
        var (_, counts) = await ads.ListAsync(companyId, "", "", "", 0, 1, ct);
        if (counts.Total > 0) return 0;
        var now = DateTime.UtcNow;
        var examples = new[]
        {
            ("Alternador 130A Hyundai Sonata / Kia Sorento 2006 a 2010", "alternador", 749.90m, 4, "ALT-130A-SON"),
            ("Farol Principal com Máscara Negra Fiat Uno — lado esquerdo", "farol", 349.90m, 3, "FAR-MN-LE"),
        };
        foreach (var (title, photo, price, stock, sku) in examples)
            await ads.CreateAsync(new AdDto
            {
                CompanyId = companyId, Title = title, PhotoKey = SeedIds.Photo(photo), Price = price,
                Stock = stock, Sku = sku, Stage = "publicado",
                Notes = "Anúncio exemplo — edite ou exclua quando quiser.",
                CreatedAt = now, UpdatedAt = now,
            }, ct);
        return examples.Length;
    }

    private static readonly (string Name, decimal Base, string Photo)[] BulkParts =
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

    private static readonly string[] BulkVehicles =
    [
        "Gol G5/G6 2008 a 2016", "Uno Mille 2004 a 2013", "Palio Fire 2001 a 2017",
        "Corsa Classic 2003 a 2016", "Onix / Prisma 2013 a 2019", "HB20 2012 a 2019",
        "Ka / Fiesta Rocam 2003 a 2014", "Sandero / Logan 2008 a 2014",
        "Civic G9 2012 a 2016", "Corolla 2009 a 2014", "Hilux 2005 a 2015",
        "Strada Working 2009 a 2020", "Saveiro G6 2014 a 2023", "Montana 2011 a 2021",
        "EcoSport 2003 a 2012", "Duster 2012 a 2020",
    ];

    private static readonly string[] BulkStages =
    [
        "publicado", "publicado", "publicado", "publicado", "publicado",
        "publicado", "pausado", "publicado", "publicado", "finalizado",
        "publicado", "revisao", "publicado", "pausado", "cadastro",
        "publicado", "publicado", "finalizado", "fotos", "publicado",
    ];

    public async Task<(int Added, int Total)> SeedUnionCatalog300Async(Guid companyId, CancellationToken ct = default)
    {
        if (!integration.IsLocal) return (0, 0);
        const int target = 300;
        var (existing, _) = await ads.ListAsync(companyId, "", "", "", 0, null, ct);

        var used = new HashSet<string>(
            existing.Where(a => a.Sku.Length > 0).Select(a => a.Sku));
        var currentTotal = existing.Count;
        var missing = target - currentTotal;
        if (missing <= 0) return (0, currentTotal);
        var now = DateTime.UtcNow;
        var seq = 0;
        for (var i = 0; i < missing; i++)
        {
            var part = BulkParts[i % BulkParts.Length];
            var vehicle = BulkVehicles[(i * 5 + i / BulkParts.Length) % BulkVehicles.Length];
            string sku;
            do { seq++; sku = $"CAT-{seq:D4}"; } while (used.Contains(sku));
            used.Add(sku);
            var stage = BulkStages[i % BulkStages.Length];
            var published = stage is "publicado" or "pausado" or "finalizado";
            var wobble = (i * 37) % 160 - 70;
            var price = Math.Max(29.90m, Math.Floor(part.Base + wobble) + 0.90m);
            var when = now.AddHours(-(i + 40));
            await ads.CreateAsync(new AdDto
            {
                CompanyId = companyId,
                Title = $"{part.Name} {vehicle}",
                PhotoKey = SeedIds.Photo(part.Photo),
                Price = price,
                Stock = (i * 7) % 20 + 1,
                Sku = sku,
                MlId = published ? $"MLB{4020000000L + i * 137}" : "",
                Stage = stage,
                Notes = "Anúncio de exemplo do catálogo ampliado (paginação).",
                CreatedAt = when,
                UpdatedAt = when,
            }, ct);
        }
        return (missing, currentTotal + missing);
    }

    private async Task<SettingsDto> GetSettingsAsync(CancellationToken ct)
    {
        var cfg = await settings.GetAsync(ct);
        if (cfg is null)
        {
            await settings.EnsureAsync(ct);
            cfg = await settings.GetAsync(ct) ?? new SettingsDto { Id = SeedIds.SettingsId };
        }
        return cfg;
    }
}
