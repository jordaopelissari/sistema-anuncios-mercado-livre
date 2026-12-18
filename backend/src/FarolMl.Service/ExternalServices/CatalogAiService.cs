using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.ExternalServices;

public sealed class CatalogAiService(ICatalogRepository catalog) : ICatalogAiService
{
    public async Task<IdentificationResult> IdentifyAsync(string photoKey, string sku)
    {
        var item = !string.IsNullOrWhiteSpace(sku)
            ? await catalog.SearchAsync("sku", sku)
            : !string.IsNullOrWhiteSpace(photoKey)
                ? await catalog.SearchAsync("foto", photoKey)
                : null;
        if (item is not null)
            return new IdentificationResult(
                item.Title, 0.92, false, item.PartNumber, item.Oem,
                "Identificado pela base de consulta (SKU/foto conhecidos).");
        return new IdentificationResult(
            "Peça não identificada automaticamente", 0.50, true, "", "",
            "Confiança abaixo do índice — a tela deve pedir a segunda opinião.");
    }
}
