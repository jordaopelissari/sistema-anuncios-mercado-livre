import { useEffect, useMemo, useRef, useState, type CSSProperties } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { AlertTriangle, ArrowLeft, Check, CheckCircle2, ImageOff, ListChecks, Loader2, Lock, LogOut, Pencil, ScanSearch, X } from "lucide-react";
import { api } from "../../api/client";
import { AguardePopup, BodyPortal, ListPager, SkeletonBlock, SkeletonRows, SortSelect, formatPrice, holdPagerInPlace, openPopupAtTop, pagerGoesUp, scrollBoxToTop, scrollToListTop, sortByListSort, type ListSort, type PagerVia } from "../../components/shared";
import { parsePriceInput } from "../anuncios/ad-helpers";
import { PriceFixCard } from "./PriceFixCard";
import { deviationLabel, priceStatusMeta, type PriceItem } from "./price-helpers";
import { photoSrc } from "../../lib/photos";

export function PriceAnalysisPage(props: {
  storeId: string;
  canChangePrice: boolean;
  // The price list's own page size (5, 10 or 15), received from the
  // settings — it is set in Configurações → Paginações, NOT here.
  pageSize: number;
  onBack: () => void;
  onLogout: () => void;
}) {
  const queryClient = useQueryClient();
  const [started, setStarted] = useState(false);
  const [analyzing, setAnalyzing] = useState(false);
  const [fixPage, setFixPage] = useState(0);
  const [listPage, setListPage] = useState(0);
  // The organizer of this page's lists — the same SortSelect
  // dropdown every list has (see ListSort). ONE choice drives both
  // lists here: the full analyzed list and the correction queue
  // follow the same order.
  const [listSort, setListSort] = useState<ListSort>("recentes");
  useEffect(() => {
    setListPage(0);
    setFixPage(0);
  }, [listSort]);
  const [fixOpen, setFixOpen] = useState(false);
  const [edits, setEdits] = useState<Record<number, string>>({});
  const [results, setResults] = useState<
    Record<number, { ml_updated: boolean; message: string }>
  >({});
  // Scroll anchors of the two paginated lists, under the same
  // system-wide rules as the Painel (see the scroll rules above):
  // the only landing is each list's right place — the analyzed
  // list's "Ordenar por" row, which sits OUTSIDE and above the
  // list's box, and the queue's top inside the overlay's own scroll
  // box (page landings in the overlay scroll that box, never the
  // page behind it).
  const fixScrollRef = useRef<HTMLDivElement | null>(null);
  const fixSectionRef = useRef<HTMLElement | null>(null);
  const priceListRef = useRef<HTMLDivElement | null>(null);
  const pageSize = props.pageSize;

  const analysisQuery = useQuery({
    queryKey: ["price-analysis", props.storeId],
    queryFn: () => api.getPriceAnalysis({ storeId: props.storeId }),
  });

  const seedMutation = useMutation({
    mutationFn: async () => await api.seedPriceCatalog({ storeId: props.storeId }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ["price-analysis"] });
      queryClient.invalidateQueries({ queryKey: ["ads"] });
    },
    onError: () => {},
  });

  const applyMutation = useMutation({
    mutationFn: async (corrections: Array<{ id: number; price: number }>) =>
      await api.applyPriceCorrections({ corrections }),
    onSuccess: (data) => {
      setResults((prev) => {
        const next = { ...prev };
        for (const r of data.results)
          next[r.id] = { ml_updated: r.ml_updated, message: r.message };
        return next;
      });
      queryClient.invalidateQueries({ queryKey: ["price-analysis"] });
      queryClient.invalidateQueries({ queryKey: ["ads"] });
    },
    onError: () => {},
  });

  const items = analysisQuery.data?.items ?? [];
  const summary = analysisQuery.data?.summary ?? null;
  // The organizer's order, applied to the whole analysis before
  // any page slice — the queue below inherits it (it filters this
  // same sorted list), so both lists read in the chosen order.
  const sortedItems = useMemo(
    () => sortByListSort(items, listSort),
    [items, listSort],
  );
  const wrongItems = useMemo(
    () => sortedItems.filter((i) => i.status !== "ok"),
    [sortedItems],
  );

  // Prefill each wrong ad's new-price field with the market median (the
  // suggested correction) the first time it shows up; never clobber what
  // the user already typed.
  useEffect(() => {
    setEdits((prev) => {
      const next = { ...prev };
      let changed = false;
      for (const item of wrongItems) {
        if (next[item.id] === undefined) {
          next[item.id] = item.market_price.toFixed(2).replace(".", ",");
          changed = true;
        }
      }
      return changed ? next : prev;
    });
  }, [wrongItems]);

// The correction queue shares the analysis list's own page size
// (5, 10 or 15, set in Configurações → Paginações): both lists page
// the same way, with the same number of items per page.
const fixPages = Math.max(1, Math.ceil(wrongItems.length / pageSize));
const safeFixPage = Math.min(fixPage, fixPages - 1);
const fixItems = wrongItems.slice(
  safeFixPage * pageSize,
  safeFixPage * pageSize + pageSize,
);

  const listPages = Math.max(1, Math.ceil(sortedItems.length / pageSize));
  const safeListPage = Math.min(listPage, listPages - 1);
  const listItems = sortedItems.slice(
    safeListPage * pageSize,
    safeListPage * pageSize + pageSize,
  );

  function goToFixPage(
    target: number,
    via: PagerVia,
    from: "top" | "bottom",
    pagerEl: HTMLElement | null,
  ) {
    const next = Math.max(0, Math.min(fixPages - 1, target));
    if (next === safeFixPage) return;
    if (pagerGoesUp(from, via, next, safeFixPage)) {
      setFixPage(next);
      // Land at the top of the overlay's own scroll box.
      scrollBoxToTop(fixScrollRef.current, fixSectionRef.current, 4);
    } else {
      // In place: hold the queue's pager inside the overlay's box.
      holdPagerInPlace(pagerEl, fixSectionRef.current);
      setFixPage(next);
    }
  }

  function goToPriceListPage(
    target: number,
    via: PagerVia,
    from: "top" | "bottom",
    pagerEl: HTMLElement | null,
  ) {
    const next = Math.max(0, Math.min(listPages - 1, target));
    if (next === safeListPage) return;
    if (pagerGoesUp(from, via, next, safeListPage)) {
      setListPage(next);
      scrollToListTop(priceListRef.current, 8);
    } else {
      holdPagerInPlace(pagerEl, priceListRef.current);
      setListPage(next);
    }
  }

  // Opening the correction overlay starts it at its top, and Esc
  // closes it like any dialog.
  useEffect(() => {
    if (!fixOpen) return;
    if (fixScrollRef.current) fixScrollRef.current.scrollTop = 0;
    const onKey = (e: KeyboardEvent) => {
      if (e.key === "Escape") setFixOpen(false);
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [fixOpen]);

  // The correction overlay belongs at the TOP of the site, in the
  // app's two-beat popup sequence (see openPopupAtTop): clicking
  // "Corrigir" first glides the page itself up to the very top, and
  // only when the glide lands does the queue open overlaid on it —
  // opening it while the page sat scrolled down is what bugged it.
  function openFixQueue() {
    openPopupAtTop(() => setFixOpen(true));
  }

  function runAnalysis() {
    setStarted(true);
    setAnalyzing(true);
    setFixPage(0);
    setListPage(0);
    setFixOpen(false);
    void analysisQuery.refetch();
    // Simulated backend round trip: the "consulta" takes a moment, like a
    // real call out to the price service would.
    window.setTimeout(() => setAnalyzing(false), 1400);
  }

  function correctionsFor(list: PriceItem[]): Array<{ id: number; price: number }> {
    const out: Array<{ id: number; price: number }> = [];
    for (const item of list) {
      const value = parsePriceInput(edits[item.id] ?? "");
      if (value != null && value > 0) out.push({ id: item.id, price: value });
    }
    return out;
  }

  const pageCorrections = correctionsFor(fixItems);
  const needsCatalog =
    summary != null && (summary.catalog_total < 40 || summary.total === 0);

  return (
    <>
      {/* Page top bar — same container and alignment as the other pages. */}
      <div className="bg-[var(--header-bg)] text-[var(--header-text)]">
        <div className="mx-auto w-full max-w-5xl px-4 pt-safe pb-5">
          <div className="mt-4 flex items-center gap-3">
            <button
              type="button"
              onClick={props.onBack}
              aria-label="Voltar à página inicial do painel"
              className="group flex shrink-0 items-center gap-1.5 rounded-full border border-white/25 px-3 py-2 text-sm font-bold"
            >
              <ArrowLeft
                size={16}
                aria-hidden
                className="transition-transform duration-200 group-hover:-translate-x-1"
              />
              Voltar
            </button>
            <div className="min-w-0 flex-1">
              <h1 className="truncate text-lg leading-tight font-extrabold">
                Análise de preços
              </h1>
              <p className="truncate text-xs opacity-70">
                Consulta simulada ao Mercado Livre · seu preço × mediana do mercado.
              </p>
            </div>
            <button
              type="button"
              onClick={props.onLogout}
              aria-label="Sair da área do admin"
              className="flex shrink-0 items-center gap-1.5 rounded-full border border-white/25 px-3 py-2 text-sm font-bold"
            >
              <LogOut size={16} aria-hidden />
              Sair
            </button>
          </div>
        </div>
      </div>

      <main className="mx-auto w-full max-w-5xl px-4 pt-5 pb-10">
        <div className="flex flex-col gap-4">
          {/* Intro / run the analysis */}
          <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
            <h2 className="flex items-center gap-2 text-base font-extrabold">
              <ScanSearch size={19} aria-hidden className="text-[var(--dim)]" />
              Consultar preços dos anúncios
            </h2>
            <p className="mt-1 text-sm text-[var(--dim)]">
              A consulta compara o preço de cada anúncio ativo e inativo com a
              mediana dos anúncios parecidos no Mercado Livre. Quem estiver
              mais de 12% acima ou abaixo da mediana entra na fila de
              correção. Consulta simulada, com dados de demonstração.
            </p>

            {needsCatalog ? (
              <div className="mt-3 rounded-lg border border-dashed border-[var(--border)] p-3">
                <p className="text-sm">
                  O catálogo tem {summary.catalog_total}{" "}
                  {summary.catalog_total === 1 ? "anúncio" : "anúncios"}.
                  Complete o cadastro até 40 itens de exemplo (ativos e
                  inativos) para rodar a análise completa.
                </p>
                <button
                  type="button"
                  onClick={() => seedMutation.mutate()}
                  disabled={seedMutation.isPending}
                  className="mt-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
                >
                  {seedMutation.isPending
                    ? "Cadastrando…"
                    : "Completar catálogo até 40 itens"}
                </button>
                {seedMutation.error ? (
                  <p className="mt-2 text-sm text-red-600">
                    Não foi possível cadastrar os itens. Tente de novo.
                  </p>
                ) : null}
                {seedMutation.isSuccess ? (
                  <p className="mt-2 text-sm text-emerald-700 dark:text-emerald-300">
                    Catálogo completo. Agora é só rodar a análise.
                  </p>
                ) : null}
              </div>
            ) : null}

            <div className="mt-3 flex flex-wrap items-center gap-2">
              <button
                type="button"
                onClick={runAnalysis}
                disabled={analyzing || analysisQuery.isPending}
                className="flex items-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 font-bold text-[var(--accent-ink)] disabled:opacity-60"
              >
                {analyzing ? (
                  <Loader2 size={18} aria-hidden className="animate-spin" />
                ) : (
                  <ScanSearch size={18} aria-hidden />
                )}
                {analyzing
                  ? "Consultando o backend…"
                  : started
                    ? "Rodar a análise de novo"
                    : "Consultar preços"}
              </button>
              {started && !analyzing && summary ? (
                <p className="text-sm text-[var(--dim)]">
                  Última consulta: {summary.total} anúncios analisados.
                </p>
              ) : null}
            </div>
            {analysisQuery.error ? (
              <p className="mt-2 text-sm text-red-600">
                A consulta falhou. Tente de novo.
              </p>
            ) : null}
          </section>

          {started && analyzing ? (
            <>
              {/* While the (simulated) backend answers, the page
                  holds the result's shape: four empty summary
                  boxes and the list's skeleton rows inside its
                  box, with the "Aguarde" popup in front — nothing
                  collapses while it loads. */}
              <section
                className="grid grid-cols-2 gap-3 sm:grid-cols-4"
                aria-hidden
              >
                {[0, 1, 2, 3].map((i) => (
                  <div
                    key={i}
                    className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-3"
                  >
                    <SkeletonBlock className="h-3 w-2/3 rounded" />
                    <SkeletonBlock className="mt-2 h-6 w-1/2 rounded" />
                  </div>
                ))}
              </section>
              <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
                <SkeletonBlock className="h-5 w-56 max-w-full rounded" />
                <div className="mt-3">
                  <SkeletonRows count={pageSize} framed={false} />
                </div>
              </section>
              <AguardePopup />
            </>
          ) : null}

          {started && !analyzing && summary ? (
            <>
              {/* Summary */}
              <section
                className="grid grid-cols-2 gap-3 sm:grid-cols-4"
                aria-label="Resumo da análise"
              >
                {[
                  { label: "Anúncios analisados", value: summary.total },
                  { label: "Com preço errado", value: summary.wrong },
                  { label: "Acima da mediana", value: summary.above },
                  { label: "Abaixo da mediana", value: summary.below },
                ].map((stat) => (
                  <div
                    key={stat.label}
                    className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-3"
                  >
                    <p className="text-2xl leading-none font-extrabold">
                      {stat.value}
                    </p>
                    <p className="mt-1 text-xs tracking-wide text-[var(--dim)] uppercase">
                      {stat.label}
                    </p>
                  </div>
                ))}
              </section>

              {/* After the analysis, the page itself shows only the
                  summary and the full table below — correcting is a
                  separate step: this button opens the correction
                  queue as an OVERLAY screen at the top of the site. */}
              {wrongItems.length > 0 ? (
                <button
                  type="button"
                  onClick={openFixQueue}
                  className="flex w-full items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-3 font-bold text-[var(--accent-ink)]"
                >
                  <Pencil size={18} aria-hidden />
                  Corrigir preços fora da faixa ({wrongItems.length})
                </button>
              ) : (
                <p className="flex items-center gap-2 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-4 py-3 text-sm text-emerald-700 dark:text-emerald-300">
                  <CheckCircle2 size={17} aria-hidden />
                  Nenhum anúncio fora da faixa. Todos os preços estão de
                  acordo com a mediana.
                </p>
              )}

              {/* Correction queue — paginated with the same price
                  page size (5, 10 or 15) as the analysis table — as
                  an overlay screen over the analysis, anchored at the
                  TOP of the site (opening it also glides the page up
                  to the top — see openFixQueue). */}
              {fixOpen ? (
                <BodyPortal>
                <div
                  className="fixed inset-0 z-50 flex items-start justify-center bg-black/50 p-4 pt-[max(1rem,env(safe-area-inset-top))] sm:items-center"
                  role="dialog"
                  aria-modal="true"
                  aria-label="Fila de correção de preços"
                  onClick={(e) => {
                    if (e.target === e.currentTarget) setFixOpen(false);
                  }}
                >
                  <div className="flex max-h-[92vh] w-full max-w-3xl flex-col overflow-hidden rounded-[var(--radius)] bg-[var(--surface)] shadow-xl">
                    <div className="flex items-center justify-between gap-2 border-b border-[var(--border)] px-4 py-3">
                      <h2 className="flex items-center gap-2 text-base font-extrabold">
                        <AlertTriangle
                          size={19}
                          aria-hidden
                          className="text-amber-500"
                        />
                        Fila de correção ({wrongItems.length})
                      </h2>
                      <button
                        type="button"
                        onClick={() => setFixOpen(false)}
                        aria-label="Fechar a fila de correção"
                        data-tooltip="Fechar a fila de correção"
                        className="btn-icon flex shrink-0 items-center justify-center rounded-full border border-[var(--border)] p-2"
                      >
                        <X size={18} aria-hidden />
                      </button>
                    </div>
                    <div
                      ref={fixScrollRef}
                      className="overflow-y-auto px-4 py-4"
                    >
                      <section ref={fixSectionRef}>
                        {wrongItems.length > 0 ? (
                          <div className="flex flex-wrap items-center justify-between gap-2">
                            <p className="text-xs text-[var(--dim)]">
                              Editando {fixItems.length} de {wrongItems.length}{" "}
                              · página {safeFixPage + 1} de {fixPages}
                            </p>
                            {/* The organizer here too — the queue is
                                a list like any other, and follows
                                the same order chosen on the page. */}
                            <SortSelect
                              value={listSort}
                              onChange={setListSort}
                              ariaLabel="Ordenar a fila de correção"
                            />
                          </div>
                        ) : null}

                {!props.canChangePrice ? (
                  <p className="mt-3 flex items-start gap-2 rounded-lg bg-amber-50 px-3 py-2.5 text-sm leading-relaxed text-amber-900 dark:bg-amber-950 dark:text-amber-200">
                    <Lock size={16} aria-hidden className="mt-0.5 shrink-0" />
                    <span>
                      Seu usuário pode <strong>ver</strong> a análise, mas
                      não pode mudar preços — a fila fica somente leitura. O
                      admin libera nas Configurações.
                    </span>
                  </p>
                ) : null}

                {wrongItems.length === 0 ? (
                  <p className="mt-3 flex items-center gap-2 text-sm text-emerald-700 dark:text-emerald-300">
                    <CheckCircle2 size={17} aria-hidden />
                    Nenhum anúncio fora da faixa. Todos os preços estão de
                    acordo com a mediana.
                  </p>
                ) : (
                  <>
                    <ul className="no-scroll-anchor mt-3 flex flex-col gap-3">
                      {fixItems.map((item, idx) => (
                        <PriceFixCard
                          key={item.id}
                          item={item}
                          enterDelayMs={idx * 70}
                          editValue={edits[item.id] ?? ""}
                          onEditChange={(value) =>
                            setEdits((prev) => ({ ...prev, [item.id]: value }))
                          }
                          onUseMedian={() =>
                            setEdits((prev) => ({
                              ...prev,
                              [item.id]: item.market_price
                                .toFixed(2)
                                .replace(".", ","),
                            }))
                          }
                          result={results[item.id] ?? null}
                          canChangePrice={props.canChangePrice}
                          onResend={() =>
                            applyMutation.mutate([
                              {
                                id: item.id,
                                price:
                                  parsePriceInput(edits[item.id] ?? "") ??
                                  item.price,
                              },
                            ])
                          }
                          resending={applyMutation.isPending}
                        />
                      ))}
                    </ul>

                    <div className="mt-4">
                      <button
                        type="button"
                        onClick={() => applyMutation.mutate(pageCorrections)}
                        disabled={
                          !props.canChangePrice ||
                          applyMutation.isPending ||
                          pageCorrections.length === 0
                        }
                        className="flex w-full items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-3 font-bold text-[var(--accent-ink)] disabled:opacity-60"
                      >
                        {applyMutation.isPending ? (
                          <Loader2 size={18} aria-hidden className="animate-spin" />
                        ) : (
                          <Check size={18} aria-hidden />
                        )}
                        Enviar correções desta tela ({pageCorrections.length})
                      </button>
                      <div className="mt-3">
                        <ListPager
                          page={safeFixPage}
                          pages={fixPages}
                          total={wrongItems.length}
                          perPage={pageSize}
                          itemLabel="para corrigir"
                          ariaLabel="Paginação da fila de correção"
                          prevLabel="Anteriores"
                          nextLabel={`Próximos ${pageSize}`}
                          onGoTo={(p, via, el) => goToFixPage(p, via, "bottom", el)}
                        />
                      </div>
                    </div>
                    <p className="mt-2 text-xs text-[var(--dim)]">
                      Enviar salva o preço novo no painel e manda a correção
                      para a publicação no Mercado Livre. O retorno de cada
                      anúncio aparece no próprio card.
                    </p>
                    {applyMutation.error ? (
                      <p className="mt-2 text-sm text-red-600">
                        Não foi possível enviar as correções. Tente de novo.
                      </p>
                    ) : null}
                  </>
                )}
                        <div className="mt-5 flex justify-center">
                          <button
                            type="button"
                            onClick={() => setFixOpen(false)}
                            className="rounded-full border border-[var(--border)] px-5 py-2 text-sm font-bold"
                          >
                            Fechar
                          </button>
                        </div>
                      </section>
                    </div>
                  </div>
                </div>
                </BodyPortal>
              ) : null}

              {/* The organizer of the analyzed list sits OUTSIDE
                  the list's box, above it — and it is this list's
                  RIGHT PLACE (see the scroll rules above): a page
                  change that goes up lands here, at the "Ordenar
                  por", not inside the box below. The organizer also
                  drives the correction queue's order. */}
              <div
                ref={priceListRef}
                className="flex flex-wrap items-end justify-between gap-2"
              >
                <p className="text-sm text-[var(--dim)]">
                  {pageSize} por página · definido em Configurações →
                  Paginações
                </p>
                <SortSelect
                  value={listSort}
                  onChange={setListSort}
                  ariaLabel="Ordenar a lista de preços"
                />
              </div>

              {/* Full analyzed list — paginated with the price list's
                  own page size (5, 10 or 15), set in Configurações →
                  Paginações; it is a separate setting from the cards
                  list's page size. */}
              <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
                <h2 className="flex items-center gap-2 text-base font-extrabold">
                  <ListChecks size={19} aria-hidden className="text-[var(--dim)]" />
                  Todos os anúncios analisados
                </h2>

                <div className="mt-3">
                  <ListPager
                    page={safeListPage}
                    pages={listPages}
                    total={sortedItems.length}
                    perPage={pageSize}
                    itemLabel="anúncios"
                    ariaLabel="Paginação da lista de preços"
                    onGoTo={(p, via, el) => goToPriceListPage(p, via, "top", el)}
                  />
                </div>

                <ul className="no-scroll-anchor mt-3 flex flex-col divide-y divide-[var(--border)]">
                  {listItems.map((item, idx) => {
                    const meta = priceStatusMeta(item.status);
                    const src = photoSrc(item.photo_key);
                    return (
                      <li
                        key={item.id}
                        style={
                          {
                            "--enter-delay": `${idx * 60}ms`,
                          } as CSSProperties
                        }
                        className="flex items-center gap-3 py-2.5 pager-card-enter"
                      >
                        {src ? (
                          <img
                            src={src}
                            alt={`Foto de ${item.title}`}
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
                          <p className="truncate text-sm font-semibold">
                            {item.title}
                          </p>
                          <p className="truncate text-xs text-[var(--dim)]">
                            {item.active ? "Ativo" : "Inativo"}
                            {item.ml_id ? ` · ${item.ml_id}` : ""} · mediana{" "}
                            {formatPrice(item.market_price)} ·{" "}
                            {deviationLabel(item)}
                          </p>
                          {item.ml_sync_status === "falhou" ? (
                            <p className="truncate text-xs font-semibold text-red-600">
                              Não alterado na publicação do ML
                            </p>
                          ) : item.ml_sync_status === "sincronizado" ? (
                            <p className="truncate text-xs text-emerald-700 dark:text-emerald-300">
                              Publicação do ML sincronizada
                            </p>
                          ) : null}
                        </div>
                        <div className="shrink-0 text-right">
                          <p className="text-sm font-extrabold">
                            {formatPrice(item.price)}
                          </p>
                          <span
                            className={`mt-0.5 inline-block rounded-full px-2 py-0.5 text-[11px] font-bold ${meta.chipClass}`}
                          >
                            {meta.label}
                          </span>
                        </div>
                      </li>
                    );
                  })}
                </ul>

                <div className="mt-3">
                  <ListPager
                    page={safeListPage}
                    pages={listPages}
                    total={sortedItems.length}
                    perPage={pageSize}
                    itemLabel="anúncios"
                    ariaLabel="Paginação da lista de preços"
                    onGoTo={(p, via, el) => goToPriceListPage(p, via, "bottom", el)}
                  />
                </div>
              </section>
            </>
          ) : null}
        </div>
      </main>
    </>
  );
}
