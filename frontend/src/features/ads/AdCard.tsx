import type { CSSProperties } from "react";
import { AlertTriangle, ArrowRight, BadgeCheck, CircleDollarSign, Eye, ImageOff, Pencil, RefreshCw, Trash2 } from "lucide-react";
import { STAGES, formatPrice, formatUpdated, stageMeta, type Ad, type Stage } from "../../components/shared";
import { nextStage } from "../../lib/app-helpers";
import { photoSrc } from "../../lib/photos";

export function AdCard(props: {
  ad: Ad;

  canManage: boolean;
  canDelete: boolean;

  templateOutdated: boolean;

  enterDelayMs?: number;
  onAdvance: (stage: Stage) => void;
  onEdit: () => void;
  onDelete: () => void;
  onViewDescription: () => void;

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
          className="h-[72px] w-[72px] shrink-0 self-start rounded-lg bg-white object-contain min-[400px]:h-20 min-[400px]:w-20 sm:h-24 sm:w-24"
          loading="lazy"
        />
      ) : (
        <div
          className="flex h-[72px] w-[72px] shrink-0 items-center justify-center self-start rounded-lg bg-[var(--bg)] text-[var(--dim)] min-[400px]:h-20 min-[400px]:w-20 sm:h-24 sm:w-24"
          aria-hidden
        >
          <ImageOff size={26} />
        </div>
      )}

      <div className="flex min-w-0 flex-1 flex-col">
        <div className="flex items-start justify-between gap-2">
          <h2 className="line-clamp-2 min-h-10 min-w-0 flex-1 text-sm leading-snug font-semibold [overflow-wrap:anywhere]">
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
        {ad.ml_sync_status === "pendente"
        || ad.ml_sync_status === "falhou" ? (
          <p
            className={`mt-1.5 flex items-start gap-1.5 rounded-lg px-2 py-1.5 text-xs leading-snug font-semibold ${
              ad.ml_sync_status === "falhou"
                ? "bg-[var(--danger-soft)] text-[var(--danger)]"
                : "bg-[var(--warning-soft)] text-[var(--warning)]"
            }`}
          >
            <AlertTriangle size={13} aria-hidden className="mt-0.5 shrink-0" />
            <span>
              <strong>
                {ad.ml_sync_status === "falhou"
                  ? "Publicação falhou: "
                  : "Publicação na fila: "}
              </strong>
              {ad.ml_sync_message?.includes("429")
                ? "limite do Mercado Livre (429). "
                : ""}
              {ad.ml_sync_message ??
                "aguardando confirmação do Mercado Livre."}
            </span>
          </p>
        ) : null}
        {ad.notes ? (
          <p className="mt-1 line-clamp-2 text-xs text-[var(--dim)] italic">
            {ad.notes}
          </p>
        ) : null}
        {props.templateOutdated ? (
          <p className="mt-1.5 flex items-start gap-1.5 rounded-lg bg-[var(--warning-soft)] px-2 py-1.5 text-xs leading-snug font-semibold text-[var(--warning)] ">
            <AlertTriangle size={13} aria-hidden className="mt-0.5 shrink-0" />
            <span>
              <strong>Identidade desatualizada:</strong> este anúncio
              está no Mercado Livre com a versão anterior do HTML,
              diferente da atual.
            </span>
          </p>
        ) : null}
        {!props.templateOutdated && ad.template_republished_at ? (
          <p className="mt-1.5 flex items-start gap-1.5 rounded-lg bg-[var(--success-soft)] px-2 py-1.5 text-xs leading-snug font-semibold text-[var(--success)] ">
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
              className="flex min-h-11 items-center gap-1 rounded-full bg-[var(--accent)] px-3 py-1.5 text-xs font-bold text-[var(--accent-ink)] sm:min-h-0"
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
                className="min-h-11 rounded-full border border-[var(--border)] bg-[var(--surface)] px-2 py-1.5 text-xs font-medium sm:min-h-0"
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
            data-tooltip="Descrição"
            className="btn-icon flex h-11 w-11 items-center justify-center gap-1 rounded-full border border-[var(--border)] text-xs font-semibold sm:h-auto sm:w-auto sm:px-3 sm:py-1.5"
          >
            <Eye size={16} aria-hidden />
            <span className="hidden sm:inline">Descrição</span>
          </button>
          {props.onRepublish ? (
            <button
              type="button"
              onClick={props.onRepublish}
              aria-label={`Republicar ${ad.title} com a nova identidade`}
              data-tooltip="Republicar com nova identidade"
              className="btn-icon flex h-11 w-11 items-center justify-center gap-1 rounded-full bg-[var(--warning-soft)] text-xs font-bold text-[var(--warning)] sm:h-auto sm:w-auto sm:px-3 sm:py-1.5"
            >
              <RefreshCw size={16} aria-hidden />
              <span className="hidden sm:inline">Republicar com nova identidade</span>
            </button>
          ) : null}
          {props.canManage ? (
            <button
              type="button"
              onClick={props.onEdit}
              aria-label={`Editar ${ad.title}`}
              data-tooltip="Editar"
              className="btn-icon flex h-11 w-11 items-center justify-center gap-1 rounded-full border border-[var(--border)] text-xs font-semibold sm:h-auto sm:w-auto sm:px-3 sm:py-1.5"
            >
              <Pencil size={16} aria-hidden />
              <span className="hidden sm:inline">Editar</span>
            </button>
          ) : null}
          {props.canDelete ? (
            <button
              type="button"
              onClick={props.onDelete}
              aria-label={`Excluir ${ad.title}`}
              data-tooltip="Excluir"
              className="btn-icon flex h-11 w-11 items-center justify-center gap-1 rounded-full border border-[var(--border)] text-xs font-semibold text-[var(--danger)] sm:h-auto sm:w-auto sm:px-3 sm:py-1.5"
            >
              <Trash2 size={16} aria-hidden />
              <span className="hidden sm:inline">Excluir</span>
            </button>
          ) : null}
        </div>
      </div>
    </li>
  );
}
