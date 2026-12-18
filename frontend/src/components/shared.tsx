import { useEffect, useRef, useState, type ReactNode } from "react";
import { createPortal } from "react-dom";
import {
  AlertTriangle,
  ArrowUpDown,
  Camera,
  ChevronDown,
  ChevronLeft,
  ChevronRight,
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
  { key: "fotos", label: "Fotos", icon: Camera, badgeClass: "bg-[var(--info-soft)] text-[var(--info)]" },
  { key: "cadastro", label: "Cadastro", icon: ClipboardList, badgeClass: "bg-[var(--warning-soft)] text-[var(--warning)] " },
  { key: "revisao", label: "Revisão", icon: Eye, badgeClass: "bg-[var(--info-soft)] text-[var(--info)]" },
  { key: "publicado", label: "Publicado", icon: CheckCircle2, badgeClass: "bg-[var(--success-soft)] text-[var(--success)] " },
  { key: "pausado", label: "Pausado", icon: PauseCircle, badgeClass: "bg-[var(--warning-soft)] text-[var(--warning)]" },
  { key: "finalizado", label: "Finalizado", icon: PackageCheck, badgeClass: "bg-[var(--neutral-soft)] text-[var(--dim)] " },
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
          <p className="mt-1 flex items-start gap-1 text-xs font-semibold text-[var(--warning)] ">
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

export type PagerVia = "prev" | "next" | "number";

export function pagerGoesUp(
  from: "top" | "bottom",
  via: PagerVia,
  target: number,
  current: number,
): boolean {

  if (via === "number" && target === 0) return true;

  if (from === "bottom") return false;

  return via === "next" || via === "prev" || target > current;
}

const SCROLL_SNAP_TOLERANCE_PX = 2;

function scrollBehavior(): ScrollBehavior {
  return window.matchMedia("(prefers-reduced-motion: reduce)").matches
    ? "auto"
    : "smooth";
}

function scrollContainerFor(el: HTMLElement): HTMLElement | null {
  let node: HTMLElement | null = el.parentElement;
  while (node) {
    const overflowY = window.getComputedStyle(node).overflowY;
    if (
      (overflowY === "auto" || overflowY === "scroll") &&
      node.scrollHeight > node.clientHeight
    ) {
      return node;
    }
    node = node.parentElement;
  }
  const doc = document.scrollingElement as HTMLElement | null;
  if (doc && doc.scrollHeight > doc.clientHeight) return doc;
  return pageScroller();
}

function isWindowScroller(box: HTMLElement): boolean {
  return (
    box === document.scrollingElement ||
    box === document.documentElement ||
    box === document.body
  );
}

function glideBoxBy(box: HTMLElement, delta: number) {
  if (Math.abs(delta) <= SCROLL_SNAP_TOLERANCE_PX) return;
  box.scrollTo({
    top: box.scrollTop + delta,
    behavior: scrollBehavior(),
  });
}

function glideAnchorToLanding(
  anchor: HTMLElement,
  box: HTMLElement,
  offsetPx: number,
) {
  const boxTop = isWindowScroller(box)
    ? 0
    : box.getBoundingClientRect().top;
  const delta = anchor.getBoundingClientRect().top - boxTop - offsetPx;
  glideBoxBy(box, delta);
}

function landAnchor(
  anchor: HTMLElement,
  box: HTMLElement,
  offsetPx: number,
  resolveBox: () => HTMLElement | null,
) {
  glideAnchorToLanding(anchor, box, offsetPx);
  const startedAt = Date.now();
  const timer = window.setInterval(() => {
    const elapsed = Date.now() - startedAt;
    if (!anchor.isConnected || elapsed >= 1600) {
      window.clearInterval(timer);
      return;
    }

    if (elapsed < 550) return;
    window.clearInterval(timer);
    const current = resolveBox();
    if (!current) return;
    const boxTop = isWindowScroller(current)
      ? 0
      : current.getBoundingClientRect().top;
    const delta = anchor.getBoundingClientRect().top - boxTop - offsetPx;
    if (Math.abs(delta) <= SCROLL_SNAP_TOLERANCE_PX) return;
    current.scrollTo({
      top: current.scrollTop + delta,
      behavior: "instant" as ScrollBehavior,
    });
  }, 100);
}

let activeHoldCancel: (() => void) | null = null;

function holdScrollPosition(
  box: HTMLElement | null,
  followEl?: HTMLElement | null,
) {
  if (!box) return;
  activeHoldCancel?.();
  const y = box.scrollTop;

  const followTop = followEl
    ? followEl.getBoundingClientRect().top
    : null;
  let stopped = false;
  const stop = () => {
    if (stopped) return;
    stopped = true;
    box.removeEventListener("wheel", stop);
    box.removeEventListener("touchmove", stop);
    if (activeHoldCancel === stop) activeHoldCancel = null;
  };
  activeHoldCancel = stop;
  box.addEventListener("wheel", stop, { passive: true });
  box.addEventListener("touchmove", stop, { passive: true });
  const startedAt = performance.now();
  const tick = () => {
    if (stopped) return;
    if (performance.now() - startedAt >= 1200) {
      stop();
      return;
    }
    if (followEl && followTop !== null && followEl.isConnected) {

      const delta = followEl.getBoundingClientRect().top - followTop;
      if (Math.abs(delta) > SCROLL_SNAP_TOLERANCE_PX) {
        box.scrollTop += delta;
      }
    } else if (Math.abs(box.scrollTop - y) > SCROLL_SNAP_TOLERANCE_PX) {
      box.scrollTop = y;
    }
    requestAnimationFrame(tick);
  };
  requestAnimationFrame(tick);
}

export function holdPagerInPlace(
  pagerEl: HTMLElement | null,
  anchorEl: HTMLElement | null,
) {
  const ref = pagerEl ?? anchorEl;
  const box = ref ? scrollContainerFor(ref) : pageScroller();
  holdScrollPosition(box, pagerEl);
}

function cancelScrollHold() {
  activeHoldCancel?.();
}

export function scrollToListTop(anchor: HTMLElement | null, offsetPx = 0) {
  if (!anchor) return;
  cancelScrollHold();
  const box = scrollContainerFor(anchor);
  if (!box) return;
  landAnchor(anchor, box, offsetPx, () => scrollContainerFor(anchor));
}

export function scrollBoxToTop(
  box: HTMLElement | null,
  anchor: HTMLElement | null,
  offsetPx = 0,
) {
  if (!box || !anchor) return;
  cancelScrollHold();
  landAnchor(anchor, box, offsetPx, () => box);
}

export function pageScroller(): HTMLElement | null {
  return (
    document.querySelector<HTMLElement>("[data-generated-space-root]") ??
    (document.scrollingElement as HTMLElement | null)
  );
}

export function openPopupAtTop(open: () => void) {
  const scroller = pageScroller();
  if (!scroller) {
    open();
    return;
  }
  const reduce = window.matchMedia(
    "(prefers-reduced-motion: reduce)",
  ).matches;
  if (reduce) {
    scroller.scrollTo({ top: 0, behavior: "auto" });
    open();
    return;
  }
  if (scroller.scrollTop <= 1) {
    open();
    return;
  }
  scroller.scrollTo({ top: 0, behavior: "smooth" });
  const startedAt = Date.now();
  const timer = window.setInterval(() => {
    if (scroller.scrollTop <= 1 || Date.now() - startedAt >= 2000) {
      window.clearInterval(timer);
      open();
    }
  }, 40);
}

let pageScrollLockCount = 0;
let pageScrollLockSaved: Array<{ el: HTMLElement; overflow: string }> = [];

function lockPageScroll() {
  if (pageScrollLockCount === 0) {
    const targets = new Set<HTMLElement>();
    const scroller = pageScroller();
    if (scroller) targets.add(scroller);
    targets.add(document.body);
    targets.add(document.documentElement);
    pageScrollLockSaved = [...targets].map((el) => {
      const overflow = el.style.overflow;
      el.style.overflow = "hidden";
      return { el, overflow };
    });
  }
  pageScrollLockCount += 1;
}

function unlockPageScroll() {
  pageScrollLockCount = Math.max(0, pageScrollLockCount - 1);
  if (pageScrollLockCount === 0) {
    for (const { el, overflow } of pageScrollLockSaved) {
      el.style.overflow = overflow;
    }
    pageScrollLockSaved = [];
  }
}

export function useLockPageScroll() {
  useEffect(() => {
    lockPageScroll();
    return unlockPageScroll;
  }, []);
}

export function BodyPortal(props: { children: ReactNode }) {
  useLockPageScroll();
  return createPortal(props.children, document.body);
}

export function pagerWindow(page: number, pages: number): Array<number | "…"> {
  const current = page + 1;
  const start = Math.max(1, Math.min(current - 1, pages - 2));
  const wanted = new Set<number>([1, pages]);
  for (let n = start; n <= Math.min(pages, start + 2); n++) wanted.add(n);
  const nums = [...wanted]
    .filter((n) => n >= 1 && n <= pages)
    .sort((a, b) => a - b);
  const out: Array<number | "…"> = [];
  let prev = 0;
  for (const n of nums) {
    if (prev > 0 && n - prev > 1) out.push("…");
    out.push(n);
    prev = n;
  }
  return out;
}

export function ListPager(props: {
  page: number;
  pages: number;
  total: number;
  perPage: number;
  itemLabel: string;
  ariaLabel: string;
  prevLabel?: string;
  nextLabel?: string;

  onGoTo: (
    page: number,
    via: PagerVia,
    pagerEl: HTMLElement | null,
  ) => void;
}) {
  const { page, pages } = props;
  const rootRef = useRef<HTMLDivElement | null>(null);
  if (pages <= 1) return null;

  const btnBase =
    "flex shrink-0 items-center justify-center gap-0.5 whitespace-nowrap rounded-full px-2 py-1.5 text-xs font-bold transition-opacity disabled:opacity-40 sm:gap-1 sm:px-3 sm:text-xs";
  return (
    <div ref={rootRef} className="no-scroll-anchor">
      <p className="text-center text-xs text-[var(--dim)]">
        Página {page + 1} de {pages} · {props.total} {props.itemLabel} ·{" "}
        {props.perPage} por página
      </p>
      <div
        className="mt-1.5 flex flex-nowrap items-center gap-1 sm:gap-1.5"
        role="group"
        aria-label={props.ariaLabel}
      >
        <button
          type="button"
          onClick={() => props.onGoTo(page - 1, "prev", rootRef.current)}
          disabled={page === 0}
          aria-label={`Página anterior: ${props.ariaLabel}`}
          className={`${btnBase} bg-[var(--info)] text-white`}
        >
          <ChevronLeft size={14} aria-hidden className="hidden sm:block" />
          {props.prevLabel ?? "Anterior"}
        </button>
        <div className="flex flex-1 flex-nowrap items-center justify-center gap-0.5 sm:gap-1.5">
          {pagerWindow(page, pages).map((n, i) =>
            n === "…" ? (
              <span
                key={`gap-${i}`}
                aria-hidden
                className="text-xs font-bold text-[var(--dim)] sm:text-xs"
              >
                …
              </span>
            ) : (
              <button
                key={n}
                type="button"
                onClick={() =>
                  props.onGoTo(n - 1, "number", rootRef.current)
                }
                disabled={n - 1 === page}
                aria-label={`Ir para a página ${n}: ${props.ariaLabel}`}
                aria-current={n - 1 === page ? "page" : undefined}
                className={`min-w-6 shrink-0 rounded-full px-1 py-1.5 text-xs font-bold sm:min-w-8 sm:px-2 sm:text-xs ${
                  n - 1 === page
                    ? "bg-[var(--text)] text-[var(--bg)]"
                    : "border border-[var(--border)] bg-[var(--surface)]"
                }`}
              >
                {n}
              </button>
            ),
          )}
        </div>
        <button
          type="button"
          onClick={() => props.onGoTo(page + 1, "next", rootRef.current)}
          disabled={page >= pages - 1}
          aria-label={`Próxima página: ${props.ariaLabel}`}
          className={`${btnBase} bg-[var(--accent)] text-[var(--accent-ink)]`}
        >
          {props.nextLabel ?? "Próxima"}
          <ChevronRight size={14} aria-hidden className="hidden sm:block" />
        </button>
      </div>
    </div>
  );
}

export function WaitPopup() {

  useLockPageScroll();
  return (
    <div
      className="pointer-events-none fixed inset-0 z-[90] flex items-center justify-center p-4"
      role="status"
      aria-label="Aguarde, carregando"
    >
      <div className="flex items-center gap-3 rounded-2xl bg-[#1a1a1e] px-5 py-4 text-white shadow-2xl">
        <span
          className="h-6 w-6 animate-spin rounded-full border-[3px] border-white/30 border-t-white"
          aria-hidden
        />
        <span className="text-base font-bold">Aguarde…</span>
      </div>
    </div>
  );
}

export function SkeletonBlock(props: { className: string }) {
  return (
    <div
      aria-hidden
      className={`skeleton-block animate-pulse bg-[var(--border)] ${props.className}`}
    />
  );
}

export function SkeletonCards(props: { count: number }) {
  return (
    <ul aria-hidden className="grid grid-cols-1 gap-3 sm:grid-cols-2">
      {Array.from({ length: props.count }, (_, i) => (
        <li
          key={i}
          className="flex gap-3 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-3"
        >
          <SkeletonBlock className="h-24 w-24 shrink-0 rounded-lg" />
          <div className="flex min-w-0 flex-1 flex-col gap-2">
            <SkeletonBlock className="h-4 w-3/4 rounded" />
            <SkeletonBlock className="h-4 w-1/2 rounded" />
            <SkeletonBlock className="h-6 w-24 rounded" />
            <SkeletonBlock className="h-3 w-2/3 rounded" />
            <div className="mt-auto flex gap-1.5 pt-1">
              <SkeletonBlock className="h-7 w-24 rounded-full" />
              <SkeletonBlock className="h-7 w-20 rounded-full" />
            </div>
          </div>
        </li>
      ))}
    </ul>
  );
}

export function SkeletonRows(props: { count: number; framed?: boolean }) {
  const framed = props.framed ?? true;
  return (
    <ul
      aria-hidden
      className={
        framed ? "flex flex-col gap-2" : "flex flex-col divide-y divide-[var(--border)]"
      }
    >
      {Array.from({ length: props.count }, (_, i) => (
        <li
          key={i}
          className={
            framed
              ? "flex items-center gap-3 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2.5"
              : "flex items-center gap-3 py-2.5"
          }
        >
          <SkeletonBlock className="h-12 w-12 shrink-0 rounded-lg" />
          <div className="flex min-w-0 flex-1 flex-col gap-1.5">
            <SkeletonBlock className="h-3.5 w-1/2 rounded" />
            <SkeletonBlock className="h-3 w-1/3 rounded" />
          </div>
          <SkeletonBlock className="h-4 w-16 shrink-0 rounded" />
        </li>
      ))}
    </ul>
  );
}

export function PagerPlaceholder() {
  const btnBase =
    "flex shrink-0 items-center justify-center gap-0.5 whitespace-nowrap rounded-full px-2 py-1.5 text-xs font-bold opacity-40 sm:gap-1 sm:px-3 sm:text-xs";
  return (
    <div aria-hidden className="no-scroll-anchor">
      <p className="text-center text-xs text-[var(--dim)]">Carregando…</p>
      <div className="mt-1.5 flex flex-nowrap items-center gap-1 sm:gap-1.5">
        <span className={`${btnBase} bg-[var(--info)] text-white`}>
          <ChevronLeft size={14} aria-hidden className="hidden sm:block" />
          Anterior
        </span>
        <div className="flex flex-1 flex-nowrap items-center justify-center gap-0.5 sm:gap-1.5">
          {[1, 2, 3].map((n) => (
            <span
              key={n}
              className="min-w-6 shrink-0 rounded-full border border-[var(--border)] bg-[var(--surface)] px-1 py-1.5 text-center text-xs font-bold opacity-40 sm:min-w-8 sm:px-2 sm:text-xs"
            >
              {n}
            </span>
          ))}
          <span className="text-xs font-bold text-[var(--dim)]">…</span>
        </div>
        <span className={`${btnBase} bg-[var(--accent)] text-[var(--accent-ink)]`}>
          Próxima
          <ChevronRight size={14} aria-hidden className="hidden sm:block" />
        </span>
      </div>
    </div>
  );
}

export type ListSort =
  | "recentes"
  | "preco_crescente"
  | "preco_decrescente"
  | "nome_az"
  | "nome_za";

export const LIST_SORT_OPTIONS: Array<{ key: ListSort; label: string }> = [
  { key: "recentes", label: "Mais recentes" },
  { key: "preco_crescente", label: "Menor preço" },
  { key: "preco_decrescente", label: "Maior preço" },
  { key: "nome_az", label: "Nome A–Z" },
  { key: "nome_za", label: "Nome Z–A" },
];

export function sortByListSort<T extends { title: string; price: number | null }>(
  items: readonly T[],
  sort: ListSort,
): T[] {
  const sorted = [...items];
  if (sort === "nome_az" || sort === "nome_za") {
    const dir = sort === "nome_az" ? 1 : -1;
    sorted.sort((a, b) => dir * a.title.localeCompare(b.title, "pt-BR"));
  } else if (sort === "preco_crescente" || sort === "preco_decrescente") {
    const dir = sort === "preco_crescente" ? 1 : -1;
    sorted.sort((a, b) => {
      if (a.price == null && b.price == null) return 0;
      if (a.price == null) return 1;
      if (b.price == null) return -1;
      return (a.price - b.price) * dir;
    });
  }
  return sorted;
}

export function ComboSelect(props: {
  caption: string;
  captionIcon?: ReactNode;
  ariaLabel: string;
  value: string;
  onChange: (value: string) => void;
  options: Array<{ value: string; label: string }>;
}) {
  return (
    <label className="flex min-w-0 flex-1 flex-col items-start gap-1 sm:flex-none">
      <span className="flex max-w-full items-center gap-1.5 truncate text-xs font-bold tracking-wide uppercase text-[var(--dim)]">
        {props.captionIcon}
        {props.caption}
      </span>
      <span className="relative block w-full sm:w-auto">
        <select
          aria-label={props.ariaLabel}
          value={props.value}
          onChange={(e) => props.onChange(e.target.value)}
          className="w-full max-w-full appearance-none truncate rounded-lg border border-[var(--border)] bg-[var(--surface)] py-2 pr-8 pl-3 text-sm font-semibold text-[var(--text)] sm:w-auto"
        >
          {props.options.map((o) => (
            <option key={o.value} value={o.value}>
              {o.label}
            </option>
          ))}
        </select>
        <ChevronDown
          size={15}
          aria-hidden
          className="pointer-events-none absolute top-1/2 right-2.5 -translate-y-1/2 text-[var(--dim)]"
        />
      </span>
    </label>
  );
}

export function SortSelect(props: {
  value: ListSort;
  onChange: (sort: ListSort) => void;
  ariaLabel: string;
}) {
  return (
    <ComboSelect
      caption="Ordenar por"
      captionIcon={<ArrowUpDown size={13} aria-hidden />}
      ariaLabel={props.ariaLabel}
      value={props.value}
      onChange={(v) => props.onChange(v as ListSort)}
      options={LIST_SORT_OPTIONS.map((o) => ({
        value: o.key,
        label: o.label,
      }))}
    />
  );
}

export function Reveal(props: { children: ReactNode }) {
  const ref = useRef<HTMLDivElement | null>(null);
  const [shown, setShown] = useState(false);
  useEffect(() => {
    const el = ref.current;
    if (!el) return;
    if (typeof IntersectionObserver === "undefined") {
      setShown(true);
      return;
    }
    const io = new IntersectionObserver(
      (entries) => {
        if (entries.some((e) => e.isIntersecting)) {
          setShown(true);
          io.disconnect();
        }
      },
      { threshold: 0.1, rootMargin: "0px 0px -6% 0px" },
    );
    io.observe(el);
    return () => io.disconnect();
  }, []);
  return (
    <div ref={ref} className={`reveal${shown ? " reveal-in" : ""}`}>
      {props.children}
    </div>
  );
}
