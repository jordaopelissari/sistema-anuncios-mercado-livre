// Shared building blocks of the store workspace: the ad/stage types,
// the funnel stage metadata, the price/date formatting and the small
// components more than one screen uses (filter chips and the
// publication row). Extracted from App.tsx in the clean-code pass —
// behavior unchanged.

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

// ── Paginação, popups e movimento (regras do sistema todo) ─────────
// Scroll rules for paginated lists, as the user settled them — they
// apply to EVERY paginated list in the system (Painel cards, price
// analysis, the correction queue, Relatórios):
//  - Próxima always glides UP to the top of the list — but ONLY when
//    the view is not already there: already at the top of the list,
//    the page just changes and nothing scrolls.
//  - The top pager's Anterior does the same: it lands at the top of
//    the list, again only when the view is outside that position.
//  - The BOTTOM pager's Anterior never scrolls: it stays right where
//    it is, even when it goes back to page 1.
//  - Page number 1 always lands at the TOP of the list too, from
//    whichever pager it was clicked in.
//  - A forward page number clicked in the TOP pager also goes up.
//  - Everything else changes the page WITHOUT scrolling: backward
//    numbers stay, and numbers chosen in the BOTTOM pager stay —
//    only the "1" ever leaves the bottom.
// The glide itself is one mechanism (scrollListToTop below): it
// moves the page's REAL scroller straight to the measured top of
// the list's anchor. The anchor sits above the list and does not
// move when the page changes, so the position can be measured right
// away — no frame waits, and no scrollIntoView rolling every
// scrollable ancestor (that rolled the header too, which read as
// the menu blinking on each click, and intermittently swallowed
// the scroll entirely, leaving the view stuck).
export type PagerVia = "prev" | "next" | "number";

export function pagerGoesUp(
  from: "top" | "bottom",
  via: PagerVia,
  target: number,
  current: number,
): boolean {
  // Page "1" always lands at the top, from either pager.
  if (via === "number" && target === 0) return true;
  if (via === "next") return true; // Próxima always goes up
  // The top pager's Anterior lands at the top of the list too;
  // the bottom pager's Anterior stays right where it is.
  if (via === "prev") return from === "top";
  // A forward number only leaves its place from the top pager.
  return from === "top" && target > current;
}

// THE one scroll mechanism for paginated lists: move `scroller`
// (the page's real scroller by default, or an overlay's own scroll
// box, e.g. the correction queue's) so the top of `el` — the
// list's anchor, the search/filters block right above it — lands
// at the top of the scroller, honouring the anchor's scroll
// margin. And ONLY when the view is not already there: if the
// anchor is already at the top (within a couple of pixels), the
// page just changes and nothing scrolls. That check is the whole
// point — a scroll that fires when the view is already in place
// is what read as the header blinking and the view getting stuck.
// Reduced motion scrolls instantly instead of gliding.
export function scrollListToTop(
  el: HTMLElement | null,
  scroller: HTMLElement | null = pageScroller(),
) {
  if (!el || !scroller) return;
  const reduce = window.matchMedia(
    "(prefers-reduced-motion: reduce)",
  ).matches;
  const margin =
    parseFloat(getComputedStyle(el).scrollMarginTop) || 0;
  const target =
    scroller.scrollTop +
    el.getBoundingClientRect().top -
    scroller.getBoundingClientRect().top -
    margin;
  if (Math.abs(scroller.scrollTop - target) <= 2) return;
  scroller.scrollTo({ top: target, behavior: reduce ? "auto" : "smooth" });
}

// THE PAGE'S REAL SCROLLER. The window itself never scrolls in this
// app: the shell's root element ([data-generated-space-root], styled
// by the SDK as position:fixed + overflow:auto) is the element that
// scrolls, and window.scrollY stays 0 forever. Every scroll-to-top
// must go through this element — scrolling the window is a no-op,
// which is exactly why an earlier version of the popup sequence
// below never actually rolled the page up: it checked window.scrollY,
// read 0 ("already at the top"), and opened the overlay over the
// still-scrolled page, which then rendered cut off. Falls back to
// the document's scrolling element if the shell root is absent.
export function pageScroller(): HTMLElement | null {
  return (
    document.querySelector<HTMLElement>("[data-generated-space-root]") ??
    (document.scrollingElement as HTMLElement | null)
  );
}

// Popups open AT THE TOP of the site, in two beats — the rule for the
// WHOLE app: clicking the button first glides the page up to the very
// top, and only when the glide lands does the popup open. Opening a
// fixed overlay while the page sits scrolled down is what bugged the
// popups (the overlay came up against the scrolled page and got cut
// off), so every popup opens through here: the delete confirmation
// and the user-releases overlay, and the price-correction queue on
// the Análise de preços page. The ONE exception is the ad-description
// popup on the Painel, which opens right where it is, over the card
// the user tapped — it does NOT come through here. The glide drives
// the page's REAL scroller (see pageScroller above), never the
// window. Already at the top (or reduced motion) the popup opens at
// once; the wait is capped so a stuck scroll can never swallow the
// click.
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

// SCROLL LOCK for overlays: while a "tela sobreposta" (modal) is
// open, the page BEHIND it must not scroll — the wheel or a finger
// drag over the dimmed backdrop used to keep rolling the list
// underneath (the ad-description overlay was the reported case).
// The lock lands on the page's REAL scroller (see pageScroller
// above) plus body/html for good measure: each gets
// `overflow: hidden` for as long as at least one overlay is open,
// and its previous inline overflow comes back when the LAST one
// closes (a counter, so stacked overlays never unlock early).
// Scrolling INSIDE the overlay is untouched — the panels carry
// their own overflow-y-auto areas, which keep working.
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

function useLockPageScroll() {
  useEffect(() => {
    lockPageScroll();
    return unlockPageScroll;
  }, []);
}

// Overlays render through this portal, straight onto document.body —
// the same route the user-releases overlay already took. An overlay
// rendered INSIDE the page sits under the shell scroller and the
// screens' enter-animation transform, and a `fixed inset-0` box in
// there does not land on the visible viewport on the phone shell:
// anchored to the start it opened above the visible area (cut off),
// anchored to the end it dropped to the very bottom of the page.
// On body, `fixed inset-0` is the real viewport, always — the popup
// covers exactly what the user is looking at, wherever the page is
// scrolled to. Mounting a BodyPortal also locks the page scroll
// (see useLockPageScroll above) for as long as the overlay is open.
export function BodyPortal(props: { children: ReactNode }) {
  useLockPageScroll();
  return createPortal(props.children, document.body);
}

// The numbered window of a pager: page 1 and the LAST page are always
// shown, plus a window of THREE consecutive pages containing the
// current one — the window slides so the edges keep their three too
// (first page: 1 2 3 … last; last page: 1 … last-2 last-1 last), with
// "…" filling the gaps. `page` arrives 0-based.
export function pagerWindow(page: number, pages: number): Array<number | "…"> {
  const current = page + 1; // 1-based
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

// One pager for every paginated list (Painel cards, price analysis):
// Anterior in blue and Próxima in the accent yellow — two clearly
// distinct colors — with the numbered window (1, last, 3 around the
// current page) between them. Rendered at the TOP and at the BOTTOM
// of its list. `page` is 0-based; onGoTo receives the 0-based target
// and WHICH control was used ("prev" / "next" / "number"), because
// the scroll rules (see pagerGoesUp) depend on it — each pager
// instance binds its own position ("top" / "bottom") in the parent.
export function ListPager(props: {
  page: number;
  pages: number;
  total: number;
  perPage: number;
  itemLabel: string;
  ariaLabel: string;
  prevLabel?: string;
  nextLabel?: string;
  onGoTo: (page: number, via: PagerVia) => void;
}) {
  const { page, pages } = props;
  if (pages <= 1) return null;
  // Anterior, the numbered window and Próxima ALWAYS stay on ONE
  // line — on the phone too: the row never wraps (flex-nowrap), the
  // buttons shrink a step on small screens, and the info text gets
  // its own line above instead of competing for the row's width.
  const btnBase =
    "flex shrink-0 items-center justify-center gap-0.5 whitespace-nowrap rounded-full px-2 py-1.5 text-[11px] font-bold transition-opacity disabled:opacity-40 sm:gap-1 sm:px-3 sm:text-xs";
  return (
    <div>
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
          onClick={() => props.onGoTo(page - 1, "prev")}
          disabled={page === 0}
          aria-label={`Página anterior: ${props.ariaLabel}`}
          className={`${btnBase} bg-blue-600 text-white`}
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
                className="text-[11px] font-bold text-[var(--dim)] sm:text-xs"
              >
                …
              </span>
            ) : (
              <button
                key={n}
                type="button"
                onClick={() => props.onGoTo(n - 1, "number")}
                disabled={n - 1 === page}
                aria-label={`Ir para a página ${n}: ${props.ariaLabel}`}
                aria-current={n - 1 === page ? "page" : undefined}
                className={`min-w-6 shrink-0 rounded-full px-1 py-1.5 text-[11px] font-bold sm:min-w-8 sm:px-2 sm:text-xs ${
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
          onClick={() => props.onGoTo(page + 1, "next")}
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

// ── Sort selector — the organizer of EVERY list ──────────────────
// The same e-commerce pattern everywhere a list appears (the
// Painel's cards, the price analysis and its correction queue, the
// Relatórios): a labelled dropdown — "Ordenar por" + a native
// <select> — never a row of buttons. The options are the same in
// every list: recentes (each list's natural order), price low→high,
// price high→low, name A→Z, name Z→A. Where the list is paginated
// on the server (Relatórios, and the Painel's cards via listAds)
// the server applies the order before the offset/limit cut; where
// the front already holds the whole list (análise de preços)
// sortByListSort applies the same order before the page slice —
// either way the order holds across the WHOLE list, not just the
// page on screen.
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

// Client-side twin of the server ordering (listAds / getReportAds):
// returns a NEW array in the chosen order; "recentes" keeps the
// order the list already has (most recently updated first, as
// served). Price sorts keep items without a price last, in both
// directions — the same rule the backend applies.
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
      if (a.price == null) return 1; // sem preço sempre por último
      if (b.price == null) return -1;
      return (a.price - b.price) * dir;
    });
  }
  return sorted;
}

// THE standardized combo box of the whole site: wherever a FILTER
// is chosen — the organizer of a list, the Painel's stage filter,
// the Relatórios report picker — it is THIS component, never a row
// of chips or buttons: the caption (the filter's description) on
// its OWN single line, above a native <select> with its chevron,
// the e-commerce pattern. The select's width is fixed by its text
// (the longest option), never stretched — so two combos can share
// one line, one aligned left and the other right, on mobile and
// desktop alike. One component, one look, everywhere.
export function ComboSelect(props: {
  caption: string;
  captionIcon?: ReactNode;
  ariaLabel: string;
  value: string;
  onChange: (value: string) => void;
  options: Array<{ value: string; label: string }>;
}) {
  return (
    <label className="flex flex-col items-start gap-1">
      <span className="flex shrink-0 items-center gap-1.5 whitespace-nowrap text-xs font-bold tracking-wide uppercase text-[var(--dim)]">
        {props.captionIcon}
        {props.caption}
      </span>
      <span className="relative block">
        <select
          aria-label={props.ariaLabel}
          value={props.value}
          onChange={(e) => props.onChange(e.target.value)}
          className="w-auto appearance-none rounded-lg border border-[var(--border)] bg-[var(--surface)] py-2 pr-8 pl-3 text-sm font-semibold text-[var(--text)]"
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

// The organizer as a ComboSelect ("Ordenar por" + the shared sort
// options). Changing it is the caller's cue to restart the list at
// page 1.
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

// Scroll reveal — the fade-up "appearing" motion used across the
// web (the AOS pattern): the wrapped block starts slightly lowered
// and transparent (the .reveal class in theme.css) and eases into
// place the FIRST time it scrolls into view, so following a link
// or scrolling reads as the content arriving, not a static wall.
// Falls back to simply visible when IntersectionObserver is
// unavailable, and theme.css shows it plainly under
// prefers-reduced-motion.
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
