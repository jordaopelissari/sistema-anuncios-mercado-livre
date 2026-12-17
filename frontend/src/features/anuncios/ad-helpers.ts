// Helpers puros dos anúncios: leitura de preço digitado e a descrição
// gravada de um anúncio (título, códigos e preço, fechando com
// "Vendedor Allef").
import { brl, type Ad } from "../../components/shared";

export function parsePriceInput(raw: string): number | null {
  const cleaned = raw.replace(/[^\d,.-]/g, "").replace(/\./g, "").replace(",", ".");
  if (!cleaned) return null;
  const value = Number(cleaned);
  return Number.isFinite(value) && value >= 0 ? value : null;
}

// Preview of the ad's final HTML (visual identity + description in the
// middle), behind the "Ver como ficou" button — available before saving,
// while registering the ad. The HTML renders inside an iframe with a bare
// `sandbox` attribute — no scripts, no same-origin access — and the copy
// button copies the exact code to paste into the Mercado Livre
// description.

// The description of a saved ad, rebuilt from what the panel stores: the
// title, the part codes and the price, closing with "Vendedor Allef".
export function adStoredDescription(ad: Ad): string {
  const lines = [
    ad.title,
    ad.part_number ? `Nº da peça: ${ad.part_number}` : "",
    ad.oem_code ? `OEM: ${ad.oem_code}` : "",
    ad.sku ? `SKU: ${ad.sku}` : "",
    ad.price != null ? `Preço: ${brl.format(ad.price)}` : "",
    "",
    "Vendedor Allef",
  ];
  return lines.filter((l) => l !== "").join("\n");
}

// Publishing requires price and stock, like Mercado Livre itself: an
// ad without them cannot go live. Returns the message for each field
// (null when valid) so both cadastro flows validate the same way.
export function priceStockErrors(
  priceValue: number | null,
  stockRaw: string,
): { price: string | null; stock: string | null } {
  const stockValue = stockRaw.trim() === "" ? null : Number(stockRaw);
  return {
    price:
      priceValue == null || priceValue <= 0
        ? "Informe um preço maior que zero para publicar."
        : null,
    stock:
      stockValue == null || !Number.isInteger(stockValue) || stockValue < 1
        ? "Informe um estoque de pelo menos 1 para publicar."
        : null,
  };
}
