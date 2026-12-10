using MpIa.Domain;

namespace MpIa.Service;

// ─────────────────────────────────────────────────────────────────────────────
// The MVP's SIMULATED external services (not the front's): everything that
// would depend on Mercado Livre or an external AI lives behind these
// interfaces. Today they are deterministic simulations; tomorrow, swap
// the implementation without touching the services or the controllers.
// ─────────────────────────────────────────────────────────────────────────────

public sealed class MercadoLibreService : IMercadoLibreService
{
    public Task<PublishResult> PublishAsync(string title, decimal? price)
    {
        // Deterministic simulation: 1 in 10 "fails", to exercise the
        // "not changed in the publication" return screen — same as the MVP.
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

/// <summary>
/// Cataloging AI (simulation with a real idea):
///  1. If the photo/SKU matches the lookup base, returns the item with
///     high confidence (0.92).
///  2. Otherwise, returns a generic suggestion with confidence 0.50 —
///     below the company's index (0.65), so the screen asks for the
///     "second opinion".
/// To make it a real AI: implement this interface calling a vision model
/// (e.g.: Azure OpenAI / GPT-4o) with the photo in base64 and the same
/// output shape — no other part of the system changes.
/// </summary>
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
