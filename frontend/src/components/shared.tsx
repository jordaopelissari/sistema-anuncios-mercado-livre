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
// analysis, reports, the correction queue):
//  - The BOTTOM pager never sends the view up: its Próxima,
//    Anterior and numbered pages change the page right where the
//    user is — at ANY page count. The single exception is the
//    numbered "1" down there, which still lands at the list's
//    RIGHT PLACE (below).
//  - In the TOP pager, Próxima, Anterior and a forward page number
//    glide up to the right place, and the numbered "1" does too.
//  - Everything else changes the page WITHOUT scrolling: backward
//    numbers in the top pager stay where they are.
//  - If the view is ALREADY at the right place, a page change
//    scrolls NOTHING — only the page changes.
//  - An in-place change is not passive: it HOLDS the scroll
//    position (holdScrollPosition below) and the lists opt out
//    of the browser's scroll anchoring (.no-scroll-anchor), so
//    the browser itself cannot move the view either — on desktop
//    its anchoring/clamping reacted to the row swap and sent
//    the view up, flashing the top of the site, which is why
//    the desktop behaved differently from the phone.
// Each list's right place is the block right above it, where the
// user works: on the Painel it is the SEARCH block (where the
// search is typed); on the Análise de preços and in the Relatórios
// it is the "Ordenar por" organizer (on the price page the
// organizer sits OUTSIDE and above the list's box). The page never
// jumps back to the very top of the screen.
// The glide (glideAnchorToLanding below) deliberately does NOT use
// scrollIntoView — that API scrolls EVERY scrollable ancestor, in
// this shell also the page hosting the app, which made the header
// flash — and it does NOT compute an absolute content offset
// either: an earlier version derived the target from the anchor's
// offset inside one assumed scroller, and wherever the shell's
// root and the window share the scrolling, that math mixed the
// two, landing the view too far down (hiding the buttons) or all
// the way up at the page's top. Instead the glide measures only
// the anchor's CURRENT displacement from its landing spot on
// screen and moves the anchor's own scroll container by exactly
// that delta: already in place, the delta is zero and nothing
// moves at all.
export type PagerVia = "prev" | "next" | "number";

export function pagerGoesUp(
  from: "top" | "bottom",
  via: PagerVia,
  target: number,
  current: number,
): boolean {
  // The numbered "1" always lands at the right place, from either
  // pager — it is the ONLY control that ever leaves the bottom
  // pager.
  if (via === "number" && target === 0) return true;
  // The bottom pager stays put: Próxima, Anterior and the other
  // numbers change the page in place, at any page count.
  if (from === "bottom") return false;
  // The top pager: Próxima and Anterior land at the right place,
  // and so does a forward number; backward numbers stay.
  return via === "next" || via === "prev" || target > current;
}

// How close (px) the anchor may sit to its landing spot and still
// count as "already there" — near enough that a glide would be
// invisible, so a page change from there scrolls nothing at all.
const SCROLL_SNAP_TOLERANCE_PX = 2;

function scrollBehavior(): ScrollBehavior {
  return window.matchMedia("(prefers-reduced-motion: reduce)").matches
    ? "auto"
    : "smooth";
}

// The scroll box that actually moves an element: its NEAREST
// scrollable ancestor. The shell's root is the usual answer, but
// asking the anchor itself — instead of assuming one global
// scroller — keeps the landing right wherever the scrolling really
// happens (the root, a nested box, or the window).
// When NO ancestor is a scroll box, the scrolling belongs to the
// document itself: in shells where the app root grows with its
// content instead of scrolling inside a fixed box, the WINDOW is
// what moves the page. The document's scrolling element is then
// the answer — but only when it can actually move (content taller
// than the viewport). Gliding the shell root in that case, as an
// earlier version did, is a silent no-op: the element cannot
// scroll, so the page changed and nothing ever went up — the
// "clico no 1 e não manda pra cima" bug. The shell root stays as
// the last resort, for a page too short to scroll anywhere.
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

// Glide ONE scroll box by `delta` px — unless the delta is within
// the tolerance, in which case nothing moves at all: the view is
// already at the right place, and only the page changes.
function glideBoxBy(box: HTMLElement, delta: number) {
  if (Math.abs(delta) <= SCROLL_SNAP_TOLERANCE_PX) return;
  box.scrollTo({
    top: box.scrollTop + delta,
    behavior: scrollBehavior(),
  });
}

// Land an anchor at the top of its scroll box's view, minus a small
// breathing offset where the list wants one. The ONLY measurement
// is the anchor's current on-screen displacement from that landing
// spot: for a normal box, the distance from the box's own top edge;
// for the window scroller, the distance from the viewport's top
// (the document element's rect moves WITH the scroll, so it is no
// reference). Moving the box by exactly that delta puts the anchor
// at the spot — no absolute offset is ever computed, so nested
// scrollers can no longer mix their positions into the result.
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

// Land an anchor at its landing spot — and CONFIRM the landing.
// The glide alone is fire-and-forget: a smooth scroll can be
// fought on its way by the browser's own scroll anchoring, by the
// page change's re-render, or by content still settling above the
// anchor, and then the view simply never arrives (the repeated
// "clico e não manda pra cima" reports). So after the glide has
// had its time, the landing is re-measured ONCE: if the anchor is
// still away from its spot, ONE instant correction moves the
// (freshly re-detected) scroll box by exactly the remaining delta.
// Already at the spot — within the tolerance — nothing moves at
// all, and a landing that happened on its own is left untouched.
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
    // The smooth glide gets its time first; correcting mid-flight
    // would cancel it and read as a jump.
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

// HOLD THE VIEW for a page change that does NOT go up. The rule
// "the bottom pager changes the page right where the user is"
// used to rest on nothing moving the scroll — but on real desktop
// browsers the view still jumped up on some changes, flashing the
// top of the site (the store header and the "Novo anúncio" button)
// for a frame before settling back: the browser's own scroll
// anchoring and scroll clamping react to the list's rows being
// swapped, and which mechanism fires differs between the desktop
// and mobile shells — that is why the desktop behaved differently
// from the phone even though the click ran the same code. So an
// in-place change now ENFORCES the rule instead of assuming it:
// the scroll box's position is captured on the click and, for a
// short window after it, any drift the browser introduces is
// undone frame by frame, before it can paint as a jump. A real
// scroll by the user (wheel / touch drag over the box) cancels
// the hold at once, and so does a landing glide (below) — the
// hold never fights the user or the pager's own glide.
let activeHoldCancel: (() => void) | null = null;

function holdScrollPosition(
  box: HTMLElement | null,
  followEl?: HTMLElement | null,
) {
  if (!box) return;
  activeHoldCancel?.();
  const y = box.scrollTop;
  // Where the followed element (the pager the user clicked) sits
  // on screen at the click: the hold keeps it exactly there.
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
      // Keep the clicked pager at the same screen position: move
      // the box by the pager's own displacement — a few px of
      // layout variance between pages, never a runaway jump.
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

// Hold a paginated list's view in place around the pager the user
// clicked: resolve that pager's own scroll box (the page scroller
// for the page lists, the overlay's box for the correction queue)
// and hold the pager at its on-screen spot.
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

// Land a paginated list at its right place: glide the list's own
// scroll container so the anchor (the block right above the list —
// the search on the Painel, the "Ordenar por" on the other pages)
// sits at the top of the view. The anchor always sits ABOVE its
// list, so its position does not depend on the incoming page's
// content and can be measured right on the click — no frame waits,
// no timing guesses. Already there, nothing scrolls.
export function scrollToListTop(anchor: HTMLElement | null, offsetPx = 0) {
  if (!anchor) return;
  cancelScrollHold();
  const box = scrollContainerFor(anchor);
  if (!box) return;
  landAnchor(anchor, box, offsetPx, () => scrollContainerFor(anchor));
}

// The same landing inside the correction queue's own scroll box:
// page landings there move that box, never the page behind it.
export function scrollBoxToTop(
  box: HTMLElement | null,
  anchor: HTMLElement | null,
  offsetPx = 0,
) {
  if (!box || !anchor) return;
  cancelScrollHold();
  landAnchor(anchor, box, offsetPx, () => box);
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
// `overflow: hidden` for as long as at least one overlay is open —
// that also hides the background's scrollbar while the popup lives,
// so it can neither be seen nor used — and its previous inline
// overflow comes back when the LAST one closes (a counter, so
// stacked overlays never unlock early). Scrolling INSIDE the
// overlay is untouched — the panels carry their own overflow-y-auto
// areas, which keep working.
// This is the ONE lock every overlay in the app goes through:
// BodyPortal below, or this hook directly for a popup that does not
// render through the portal.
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
  // The third argument is THIS pager's own root element: an
  // in-place page change holds the view by keeping the clicked
  // pager at its on-screen spot (see holdPagerInPlace).
  onGoTo: (
    page: number,
    via: PagerVia,
    pagerEl: HTMLElement | null,
  ) => void;
}) {
  const { page, pages } = props;
  const rootRef = useRef<HTMLDivElement | null>(null);
  if (pages <= 1) return null;
  // Anterior, the numbered window and Próxima ALWAYS stay on ONE
  // line — on the phone too: the row never wraps (flex-nowrap), the
  // buttons shrink a step on small screens, and the info text gets
  // its own line above instead of competing for the row's width.
  const btnBase =
    "flex shrink-0 items-center justify-center gap-0.5 whitespace-nowrap rounded-full px-2 py-1.5 text-[11px] font-bold transition-opacity disabled:opacity-40 sm:gap-1 sm:px-3 sm:text-xs";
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
                onClick={() =>
                  props.onGoTo(n - 1, "number", rootRef.current)
                }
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

// ── Loading treatment: "Aguarde" popup + skeleton ────────────────
// When a list's data is not on screen yet (the first visit to a
// page/screen — later visits answer from cache and never show
// this), the loading NEVER replaces the layout with a bare text:
// a bare "Carregando…" paragraph is much shorter than the list,
// so the page's height collapsed, the browser clamped the scroll
// up and the top of the site (store header, "Novo anúncio")
// flashed for a moment before the data landed — the blink the
// user kept reporting on first visits. Instead, the structure
// stays whole — pagers included — the items' places are held by
// skeleton boxes (empty shapes with a soft pulse, no data), and
// an "Aguarde" popup floats in front, in black, while it loads.
export function AguardePopup() {
  // A loading popup too: while it floats in front, the page behind
  // it cannot scroll and its scrollbar is hidden. It is transient,
  // not dismissible — it goes away when the load ends — so there is
  // no backdrop tap to close it, unlike the dialogs.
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

// One empty placeholder block of a skeleton (see above).
export function SkeletonBlock(props: { className: string }) {
  return (
    <div
      aria-hidden
      className={`skeleton-block animate-pulse bg-[var(--border)] ${props.className}`}
    />
  );
}

// Skeleton of the Painel's cards grid: same grid, same card shape
// (photo box, title lines, price, action pills) — no data inside.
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

// Skeleton of a rows list (Relatórios, Análise de preços): one
// empty row per item the page will hold — photo box, two text
// lines, price block. `framed` rows carry their own border (the
// Relatórios look); plain rows sit in a divided list (the price
// analysis look).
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

// The pager's placeholder while a list loads: the SAME shape as
// ListPager — Anterior, the numbered window, Próxima — visible
// but inert, so a loading list keeps its pagers above and below
// instead of losing them until the data arrives.
export function PagerPlaceholder() {
  const btnBase =
    "flex shrink-0 items-center justify-center gap-0.5 whitespace-nowrap rounded-full px-2 py-1.5 text-[11px] font-bold opacity-40 sm:gap-1 sm:px-3 sm:text-xs";
  return (
    <div aria-hidden className="no-scroll-anchor">
      <p className="text-center text-xs text-[var(--dim)]">Carregando…</p>
      <div className="mt-1.5 flex flex-nowrap items-center gap-1 sm:gap-1.5">
        <span className={`${btnBase} bg-blue-600 text-white`}>
          <ChevronLeft size={14} aria-hidden className="hidden sm:block" />
          Anterior
        </span>
        <div className="flex flex-1 flex-nowrap items-center justify-center gap-0.5 sm:gap-1.5">
          {[1, 2, 3].map((n) => (
            <span
              key={n}
              className="min-w-6 shrink-0 rounded-full border border-[var(--border)] bg-[var(--surface)] px-1 py-1.5 text-center text-[11px] font-bold opacity-40 sm:min-w-8 sm:px-2 sm:text-xs"
            >
              {n}
            </span>
          ))}
          <span className="text-[11px] font-bold text-[var(--dim)]">…</span>
        </div>
        <span className={`${btnBase} bg-[var(--accent)] text-[var(--accent-ink)]`}>
          Próxima
          <ChevronRight size={14} aria-hidden className="hidden sm:block" />
        </span>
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
