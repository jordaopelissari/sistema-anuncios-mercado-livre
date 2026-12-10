import type { CSSProperties } from "react";
import { AlertTriangle, ArrowRight, BadgeCheck, CircleDollarSign, Eye, ImageOff, Pencil, RefreshCw, Trash2 } from "lucide-react";
import { STAGES, formatPrice, formatUpdated, stageMeta, type Ad, type Stage } from "../../components/shared";
import { nextStage } from "../../lib/app-helpers";
import { photoSrc } from "../../lib/photos";

export function AdCard(props: {
  ad: Ad;
  // canManage: the user may change this ad (move stage, edit) — released
  // with the publish permission. canDelete: admin only. A view-only user
  // (e.g. jordao) sees just the Descrição button.
  canManage: boolean;
  canDelete: boolean;
  // The visual-identity HTML changed after this ad was published: its
  // Mercado Livre description still carries the previous version.
  templateOutdated: boolean;
  // Paginated-list entrance: stagger delay (ms) for the rise-in
  // (see .pager-card-enter in theme.css).
  enterDelayMs?: number;
  onAdvance: (stage: Stage) => void;
  onEdit: () => void;
  onDelete: () => void;
  onViewDescription: () => void;
  // Opens the bulk-republish queue — only passed for outdated ads
  // when the user holds the identity release (the function rides on
  // edit_identity; without it the button does not exist).
  onRepublish?: () => void;
}) {
  const { ad } = props;
  const meta = stageMeta(ad.stage);
  const StageIcon = meta.icon;
  const next = nextStage(ad.stage);
  const src = photoSrc(ad.photo_key);

  return (
    <li
      style={
        {
          "--enter-delay": `${props.enterDelayMs ?? 0}ms`,
        } as CSSProperties
      }
      className={`card-clickable flex h-full min-w-0 gap-3 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-3 pager-card-enter`}
    >
      {src ? (
        <img
          src={src}
          alt={`Foto de ${ad.title}`}
          className="h-24 w-24 shrink-0 self-start rounded-lg bg-white object-contain"
          loading="lazy"
        />
      ) : (
        <div
          className="flex h-24 w-24 shrink-0 items-center justify-center self-start rounded-lg bg-[var(--bg)] text-[var(--dim)]"
          aria-hidden
        >
          <ImageOff size={26} />
        </div>
      )}

      <div className="flex min-w-0 flex-1 flex-col">
        <div className="flex items-start justify-between gap-2">
          <h2 className="line-clamp-2 min-h-10 text-sm leading-snug font-semibold">
            {ad.title}
          </h2>
          <span
            className={`flex shrink-0 items-center gap-1 rounded-full px-2 py-0.5 text-xs font-bold ${meta.badgeClass}`}
          >
            <StageIcon size={13} aria-hidden />
            {meta.label}
          </span>
        </div>

        <p className="mt-1 flex items-center gap-1 text-lg font-extrabold">
          <CircleDollarSign size={17} aria-hidden className="text-[var(--dim)]" />
          {formatPrice(ad.price)}
        </p>

        <p className="mt-0.5 truncate text-xs text-[var(--dim)]">
          {[
            ad.sku ? `SKU ${ad.sku}` : null,
            ad.barcode ? `Cód. barras ${ad.barcode}` : null,
            ad.stock != null ? `Estoque ${ad.stock}` : null,
            ad.ml_id ? ad.ml_id : null,
            `atualizado em ${formatUpdated(ad.updated_at)}`,
          ]
            .filter(Boolean)
            .join(" · ")}
        </p>
        {ad.notes ? (
          <p className="mt-1 line-clamp-2 text-xs text-[var(--dim)] italic">
            {ad.notes}
          </p>
        ) : null}
        {props.templateOutdated ? (
          <p className="mt-1.5 flex items-start gap-1.5 rounded-lg bg-amber-50 px-2 py-1.5 text-xs leading-snug font-semibold text-amber-900 dark:bg-amber-950 dark:text-amber-200">
            <AlertTriangle size={13} aria-hidden className="mt-0.5 shrink-0" />
            <span>
              <strong>Identidade desatualizada:</strong> este anúncio
              está no Mercado Livre com a versão anterior do HTML,
              diferente da atual.
            </span>
          </p>
        ) : null}
        {!props.templateOutdated && ad.template_republished_at ? (
          <p className="mt-1.5 flex items-start gap-1.5 rounded-lg bg-emerald-50 px-2 py-1.5 text-xs leading-snug font-semibold text-emerald-900 dark:bg-emerald-950 dark:text-emerald-200">
            <BadgeCheck size={13} aria-hidden className="mt-0.5 shrink-0" />
            Republicado com a nova identidade em{" "}
            {new Date(ad.template_republished_at).toLocaleDateString(
              "pt-BR",
              { day: "2-digit", month: "short", year: "numeric" },
            )}
            .
          </p>
        ) : null}

        <div className="mt-auto flex flex-wrap items-center gap-1.5 pt-2.5">
          {next && props.canManage ? (
            <button
              type="button"
              onClick={() => props.onAdvance(next)}
              className="flex items-center gap-1 rounded-full bg-[var(--accent)] px-3 py-1.5 text-xs font-bold text-[var(--accent-ink)]"
            >
              Mover para {stageMeta(next).label}
              <ArrowRight size={14} aria-hidden />
            </button>
          ) : null}
          {props.canManage ? (
            <>
              <label className="sr-only" htmlFor={`stage-${ad.id}`}>
                Etapa de {ad.title}
              </label>
              <select
                id={`stage-${ad.id}`}
                aria-label={`Etapa de ${ad.title}`}
                value={ad.stage}
                onChange={(e) => props.onAdvance(e.target.value as Stage)}
                className="rounded-full border border-[var(--border)] bg-[var(--surface)] px-2 py-1.5 text-xs font-medium"
              >
                {STAGES.map((s) => (
                  <option key={s.key} value={s.key}>
                    {s.label}
                  </option>
                ))}
              </select>
            </>
          ) : null}
          <button
            type="button"
            onClick={props.onViewDescription}
            aria-label={`Ver descrição de ${ad.title}`}
            className="flex items-center gap-1 rounded-full border border-[var(--border)] px-3 py-1.5 text-xs font-semibold"
          >
            <Eye size={13} aria-hidden />
            Descrição
          </button>
          {props.onRepublish ? (
            <button
              type="button"
              onClick={props.onRepublish}
              aria-label={`Republicar ${ad.title} com a nova identidade`}
              className="flex items-center gap-1 rounded-full bg-amber-400 px-3 py-1.5 text-xs font-bold text-amber-950"
            >
              <RefreshCw size={13} aria-hidden />
              Republicar com nova identidade
            </button>
          ) : null}
          {props.canManage ? (
            <button
              type="button"
              onClick={props.onEdit}
              aria-label={`Editar ${ad.title}`}
              className="flex items-center gap-1 rounded-full border border-[var(--border)] px-3 py-1.5 text-xs font-semibold"
            >
              <Pencil size={13} aria-hidden />
              Editar
            </button>
          ) : null}
          {props.canDelete ? (
            <button
              type="button"
              onClick={props.onDelete}
              aria-label={`Excluir ${ad.title}`}
              className="flex items-center gap-1 rounded-full border border-[var(--border)] px-3 py-1.5 text-xs font-semibold text-red-600"
            >
              <Trash2 size={13} aria-hidden />
              Excluir
            </button>
          ) : null}
        </div>
      </div>
    </li>
  );
}
