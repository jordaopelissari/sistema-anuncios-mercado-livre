// Tipos e helpers da Análise de preços: tamanhos de página, o selo de
// cada status (acima/abaixo/de acordo com a mediana) e o texto do desvio.
import { api, type ApiResponse } from "../../api/client";

export type PriceItem = ApiResponse<typeof api, "getPriceAnalysis">["items"][number];
export type PriceStatus = PriceItem["status"];

// The correction queue is edited in batches of at most 5 ads at a time.
export const FIX_PAGE_SIZE = 5;
// The full analyzed list is paginated with a configurable page size.
export const LIST_PAGE_SIZES = [10, 20, 50] as const;

export function priceStatusMeta(status: PriceStatus): { label: string; chipClass: string } {
  if (status === "acima")
    return {
      label: "Acima da mediana",
      chipClass: "bg-red-100 text-red-900 dark:bg-red-950 dark:text-red-200",
    };
  if (status === "abaixo")
    return {
      label: "Abaixo da mediana",
      chipClass: "bg-amber-100 text-amber-900 dark:bg-amber-950 dark:text-amber-200",
    };
  return {
    label: "De acordo",
    chipClass: "bg-emerald-100 text-emerald-900 dark:bg-emerald-950 dark:text-emerald-200",
  };
}

export function deviationLabel(item: PriceItem): string {
  const pct = Math.abs(item.deviation_pct);
  if (item.status === "acima") return `+${pct}% acima da mediana`;
  if (item.status === "abaixo") return `−${pct}% abaixo da mediana`;
  return `${item.deviation_pct >= 0 ? "+" : "−"}${pct}% da mediana`;
}
