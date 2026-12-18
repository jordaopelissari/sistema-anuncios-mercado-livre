import { brl, type Ad } from "../../components/shared";

export function parsePriceInput(raw: string): number | null {
  const cleaned = raw.replace(/[^\d,.-]/g, "").replace(/\./g, "").replace(",", ".");
  if (!cleaned) return null;
  const value = Number(cleaned);
  return Number.isFinite(value) && value >= 0 ? value : null;
}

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
