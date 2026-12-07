import type { CSSProperties } from "react";
import { AlertTriangle, BadgeCheck, CheckCircle2, ImageOff, RotateCcw } from "lucide-react";
import { formatPrice } from "../../components/shared";
import { parsePriceInput } from "../anuncios/ad-helpers";
import { deviationLabel, priceStatusMeta, type PriceItem } from "./price-helpers";
import { photoSrc } from "../../lib/photos";

export function PriceFixCard(props: {
  item: PriceItem;
  // Paginated-list entrance (same motion as the Painel cards).
  enterDelayMs?: number;
  flash?: boolean;
  editValue: string;
  onEditChange: (value: string) => void;
  onUseMedian: () => void;
  result: { ml_updated: boolean; message: string } | null;
  canChangePrice: boolean;
  onResend: () => void;
  resending: boolean;
}) {
  const { item } = props;
  const meta = priceStatusMeta(item.status);
  const src = photoSrc(item.photo_key);
  const editValid = (() => {
    const v = parsePriceInput(props.editValue);
    return v != null && v > 0;
  })();

  return (
    <li
      style={
        {
          "--enter-delay": `${props.enterDelayMs ?? 0}ms`,
        } as CSSProperties
      }
      className={`rounded-[var(--radius)] border border-[var(--border)] bg-[var(--bg)] p-3 ${
        props.flash ? "pager-card-flash" : "pager-card-enter"
      }`}
    >
      <div className="flex gap-3">
        {src ? (
          <img
            src={src}
            alt={`Foto de ${item.title}`}
            className="h-20 w-20 shrink-0 self-start rounded-lg bg-white object-contain"
            loading="lazy"
          />
        ) : (
          <div
            className="flex h-20 w-20 shrink-0 items-center justify-center self-start rounded-lg bg-[var(--surface)] text-[var(--dim)]"
            aria-hidden
          >
            <ImageOff size={24} />
          </div>
        )}
        <div className="min-w-0 flex-1">
          <div className="flex items-start justify-between gap-2">
            <h3 className="line-clamp-2 text-sm leading-snug font-semibold">
              {item.title}
            </h3>
            <span
              className={`shrink-0 rounded-full px-2 py-0.5 text-[11px] font-bold ${meta.chipClass}`}
            >
              {meta.label}
            </span>
          </div>
          <p className="mt-0.5 text-xs text-[var(--dim)]">
            {item.active ? "Ativo no ML" : "Inativo (pausado)"}
            {item.ml_id ? ` · ${item.ml_id}` : ""} · {item.comparables}{" "}
            anúncios comparados
          </p>
          <dl className="mt-2 grid grid-cols-3 gap-2 text-center">
            <div className="rounded-lg bg-[var(--surface)] px-1 py-1.5">
              <dt className="text-[10px] tracking-wide text-[var(--dim)] uppercase">
                Seu preço
              </dt>
              <dd className="text-sm font-extrabold">{formatPrice(item.price)}</dd>
            </div>
            <div className="rounded-lg bg-[var(--surface)] px-1 py-1.5">
              <dt className="text-[10px] tracking-wide text-[var(--dim)] uppercase">
                Mediana ML
              </dt>
              <dd className="text-sm font-extrabold">
                {formatPrice(item.market_price)}
              </dd>
            </div>
            <div className="rounded-lg bg-[var(--surface)] px-1 py-1.5">
              <dt className="text-[10px] tracking-wide text-[var(--dim)] uppercase">
                Desvio
              </dt>
              <dd className="text-sm font-extrabold">{deviationLabel(item)}</dd>
            </div>
          </dl>
          <p className="mt-1.5 text-xs text-[var(--dim)]">
            Faixa de acordo: {formatPrice(item.band_min)} a{" "}
            {formatPrice(item.band_max)}
          </p>
        </div>
      </div>

      <div className="mt-3 flex flex-col gap-2 sm:flex-row sm:items-end">
        <label className="flex-1">
          <span className="text-xs font-semibold text-[var(--dim)]">
            Novo preço
          </span>
          <span className="mt-1 flex items-center gap-1 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2">
            <span className="text-sm text-[var(--dim)]">R$</span>
            <input
              type="text"
              inputMode="decimal"
              aria-label={`Novo preço de ${item.title}`}
              value={props.editValue}
              onChange={(e) => props.onEditChange(e.target.value)}
              disabled={!props.canChangePrice}
              className="w-full bg-transparent text-base font-bold outline-none disabled:opacity-50"
            />
          </span>
        </label>
        <button
          type="button"
          onClick={props.onUseMedian}
          disabled={!props.canChangePrice}
          className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2.5 text-sm font-semibold disabled:opacity-50"
        >
          Usar mediana ({formatPrice(item.market_price)})
        </button>
      </div>
      {!editValid ? (
        <p className="mt-1.5 text-xs text-red-600">
          Digite um preço válido para enviar a correção deste anúncio.
        </p>
      ) : null}

      {props.result ? (
        <div
          className={`mt-3 flex items-start gap-2 rounded-lg px-3 py-2 text-sm ${
            props.result.ml_updated
              ? "bg-emerald-100 text-emerald-900 dark:bg-emerald-950 dark:text-emerald-200"
              : "bg-red-100 text-red-900 dark:bg-red-950 dark:text-red-200"
          }`}
          role="status"
        >
          {props.result.ml_updated ? (
            <CheckCircle2 size={17} aria-hidden className="mt-0.5 shrink-0" />
          ) : (
            <AlertTriangle size={17} aria-hidden className="mt-0.5 shrink-0" />
          )}
          <div className="min-w-0 flex-1">
            <p>{props.result.message}</p>
            {!props.result.ml_updated ? (
              <button
                type="button"
                onClick={props.onResend}
                disabled={props.resending || !props.canChangePrice}
                className="mt-1.5 flex items-center gap-1.5 rounded-full bg-red-600 px-3 py-1.5 text-xs font-bold text-white disabled:opacity-60"
              >
                <RotateCcw size={13} aria-hidden />
                Reenviar ao Mercado Livre
              </button>
            ) : null}
          </div>
        </div>
      ) : item.ml_sync_status === "falhou" && item.ml_sync_message ? (
        <div
          className="mt-3 flex items-start gap-2 rounded-lg bg-red-100 px-3 py-2 text-sm text-red-900 dark:bg-red-950 dark:text-red-200"
          role="status"
        >
          <AlertTriangle size={17} aria-hidden className="mt-0.5 shrink-0" />
          <div className="min-w-0 flex-1">
            <p>{item.ml_sync_message}</p>
            <button
              type="button"
              onClick={props.onResend}
              disabled={props.resending || !props.canChangePrice}
              className="mt-1.5 flex items-center gap-1.5 rounded-full bg-red-600 px-3 py-1.5 text-xs font-bold text-white disabled:opacity-60"
            >
              <RotateCcw size={13} aria-hidden />
              Reenviar ao Mercado Livre
            </button>
          </div>
        </div>
      ) : item.ml_sync_status === "sincronizado" ? (
        <p className="mt-3 flex items-center gap-1.5 text-xs text-emerald-700 dark:text-emerald-300">
          <BadgeCheck size={14} aria-hidden />
          Última correção já sincronizada com a publicação do Mercado Livre.
        </p>
      ) : null}
    </li>
  );
}
