// Shared building blocks of the store workspace: the ad/stage types,
// the funnel stage metadata, the price/date formatting and the small
// components more than one screen uses (filter chips and the
// publication row). Extracted from App.tsx in the clean-code pass —
// behavior unchanged.

import {
  AlertTriangle,
  Camera,
  CheckCircle2,
  ClipboardList,
  Eye,
  ImageOff,
  PackageCheck,
  PauseCircle,
} from "lucide-react";
import { api, type ApiResponse } from "../api/client";
import { photoSrc } from "../lib/photos";

export type Ad = ApiResponse<typeof api, "listAds">["ads"][number];
export type Stage = Ad["stage"];
export type AppSettings = ApiResponse<typeof api, "getSettings">["settings"];
export type PaginationConfig = AppSettings["pagination"];
export type PageSize = 10 | 20 | 50;

export const STAGES: Array<{
  key: Stage;
  label: string;
  icon: typeof Camera;
  badgeClass: string;
}> = [
  { key: "fotos", label: "Fotos", icon: Camera, badgeClass: "bg-sky-100 text-sky-900 dark:bg-sky-950 dark:text-sky-200" },
  { key: "cadastro", label: "Cadastro", icon: ClipboardList, badgeClass: "bg-amber-100 text-amber-900 dark:bg-amber-950 dark:text-amber-200" },
  { key: "revisao", label: "Revisão", icon: Eye, badgeClass: "bg-violet-100 text-violet-900 dark:bg-violet-950 dark:text-violet-200" },
  { key: "publicado", label: "Publicado", icon: CheckCircle2, badgeClass: "bg-emerald-100 text-emerald-900 dark:bg-emerald-950 dark:text-emerald-200" },
  { key: "pausado", label: "Pausado", icon: PauseCircle, badgeClass: "bg-orange-100 text-orange-900 dark:bg-orange-950 dark:text-orange-200" },
  { key: "finalizado", label: "Finalizado", icon: PackageCheck, badgeClass: "bg-zinc-200 text-zinc-800 dark:bg-zinc-800 dark:text-zinc-200" },
];

export function stageMeta(stage: Stage) {
  return STAGES.find((s) => s.key === stage) ?? STAGES[0]!;
}

export const brl = new Intl.NumberFormat("pt-BR", {
  style: "currency",
  currency: "BRL",
});

export function formatPrice(value: number | null): string {
  return value == null ? "Preço a definir" : brl.format(value);
}

export function formatUpdated(iso: string): string {
  return new Date(iso).toLocaleDateString("pt-BR", {
    day: "2-digit",
    month: "short",
  });
}

export function FilterChip(props: {
  active: boolean;
  onClick: () => void;
  label: string;
  count: number;
}) {
  return (
    <button
      type="button"
      onClick={props.onClick}
      aria-pressed={props.active}
      className={
        props.active
          ? "rounded-full bg-[var(--text)] px-3 py-1.5 text-sm font-bold text-[var(--bg)]"
          : "rounded-full border border-[var(--border)] bg-[var(--surface)] px-3 py-1.5 text-sm font-medium"
      }
    >
      {props.label}
      <span className="ml-1.5 opacity-60">{props.count}</span>
    </button>
  );
}

export function PublicationRow(props: { ad: Ad }) {
  const ad = props.ad;
  const src = photoSrc(ad.photo_key);
  const meta = stageMeta(ad.stage);
  const StageIcon = meta.icon;
  return (
    <li className="flex items-center gap-3 py-2.5">
      {src ? (
        <img
          src={src}
          alt={`Foto de ${ad.title}`}
          className="h-12 w-12 shrink-0 rounded-lg bg-white object-contain"
          loading="lazy"
        />
      ) : (
        <div
          className="flex h-12 w-12 shrink-0 items-center justify-center rounded-lg bg-[var(--bg)] text-[var(--dim)]"
          aria-hidden
        >
          <ImageOff size={20} />
        </div>
      )}
      <div className="min-w-0 flex-1">
        <p className="truncate text-sm font-semibold">{ad.title}</p>
        <p className="mt-0.5 truncate text-xs text-[var(--dim)]">
          {[
            formatPrice(ad.price),
            ad.ml_id,
            `atualizado em ${formatUpdated(ad.updated_at)}`,
          ]
            .filter(Boolean)
            .join(" · ")}
        </p>
        {ad.template_outdated ? (
          <p className="mt-1 flex items-start gap-1 text-xs font-semibold text-amber-700 dark:text-amber-300">
            <AlertTriangle size={12} aria-hidden className="mt-0.5 shrink-0" />
            Identidade visual diferente da atual — a publicação não foi
            atualizada.
          </p>
        ) : null}
      </div>
      <span
        className={`flex shrink-0 items-center gap-1 rounded-full px-2 py-0.5 text-xs font-bold ${meta.badgeClass}`}
      >
        <StageIcon size={13} aria-hidden />
        {meta.label}
      </span>
    </li>
  );
}
