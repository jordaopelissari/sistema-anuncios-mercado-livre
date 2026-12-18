using MpIa.Domain;

namespace MpIa.Service;

public sealed class MercadoLibreService : IMercadoLibreService
{
    public Task<PublishResult> PublishAsync(string title, decimal? price)
    {

        var failed = Math.Abs(title.GetHashCode()) % 10 == 0;
        if (failed)
            return Task.FromResult(new PublishResult(false, "",
                "Mercado Livre: a publicação não aceitou a alteração (simulação de retorno)."));
        var mlb = "MLB" + (1000000000 + Math.Abs(title.GetHashCode()) % 899999999);
        return Task.FromResult(new PublishResult(true, mlb,
            "Mercado Livre: publicação atualizada (simulação — sem chamada real ao Mercado Livre)."));
    }

    public Task<(decimal, int)> ComparePriceAsync(int adId, decimal currentPrice, decimal? savedMarketPrice)
    {
        var market = savedMarketPrice ?? Math.Round(currentPrice * 1.03m, 2);
        return Task.FromResult((market, 5 + adId % 12));
    }
}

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
