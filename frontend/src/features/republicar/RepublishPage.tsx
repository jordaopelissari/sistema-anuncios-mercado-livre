import { useEffect, useRef, useState, type CSSProperties } from "react";
import { useMutation, useQuery, useQueryClient, keepPreviousData } from "@tanstack/react-query";
import { AlertTriangle, ArrowLeft, BadgeCheck, CheckCircle2, Eye, ImageOff, Loader2, LogOut, RefreshCw, Search } from "lucide-react";
import { api } from "../../api/client";
import { AguardePopup, ListPager, PagerPlaceholder, SkeletonRows, SortSelect, formatPrice, holdPagerInPlace, pagerGoesUp, scrollToListTop, stageMeta, type ListSort, type PagerVia } from "../../components/shared";
import { buildAdHtml, type AdTemplate } from "../../lib/app-helpers";
import { photoSrc } from "../../lib/photos";
import { AdHtmlPreview } from "../anuncios/AdHtmlPreview";
import { adStoredDescription } from "../anuncios/ad-helpers";
import { ScreenTutorial } from "../tutorial/ScreenTutorial";

// The bulk-republish queue — the same pattern as the price
// analysis: entering the page fetches NOTHING. The user picks the
// order in the "Ordenar por" filter and clicks "Buscar fila" to
// bring the queue in that order, and the list is paginated ON THE
// SERVER with offset + limit (getRepublishQueue): the front asks
// for exactly one page — offset = page × limit — in the queue's
// OWN page size (10, 20 or 50, the "Paginações" setting in
// Configurações, shown with the identity release) and renders only
// it. So the queue is worked LITTLE BY LITTLE: each page is one
// batch — "Selecionar todos" marks only the page on screen,
// "Republicar selecionados" sends that batch, the republished ads
// leave the queue and the next ones slide into the page. The
// function rides on the identity release (edit_identity) — the
// page only exists for whoever holds it. Each row carries the
// published-vs-current identity states and a before/after preview;
// republishAdsWithNewIdentity re-stamps each ad with the current
// identity (the badge disappears) and records the republication on
// the ad.
export function RepublishPage(props: {
  storeId: string;
  pageSize: number;
  adTemplate: AdTemplate;
  onBack: () => void;
  onLogout: () => void;
}) {
  const queryClient = useQueryClient();
  const pageSize = props.pageSize;
  // Entering fetches nothing: the queue only comes when the user
  // clicks "Buscar fila", in the order the filter holds at that
  // moment. Changing the order afterwards restarts the list at
  // page 1, like every list's organizer.
  const [started, setStarted] = useState(false);
  const [sort, setSort] = useState<ListSort>("recentes");
  const [page, setPage] = useState(0);
  useEffect(() => {
    setPage(0);
  }, [sort]);
  // Scroll anchor of the queue: the filter row above the list —
  // this list's right place (see the scroll rules above).
  const listTopRef = useRef<HTMLDivElement | null>(null);

  const queueQuery = useQuery({
    queryKey: ["republish-queue", props.storeId, sort, page, pageSize],
    queryFn: () =>
      api.getRepublishQueue({
        storeId: props.storeId,
        sort,
        offset: page * pageSize,
        limit: pageSize,
      }),
    enabled: started,
    // While the next page is on its way, the previous page's rows
    // and TOTAL stay on screen. Without this, `data` went undefined
    // mid-flight, the total collapsed to 0, the page count fell to
    // 1 and the clamp below bounced the state back to page 1 (the
    // same trap Relatórios already documents).
    placeholderData: keepPreviousData,
  });
  const rows = queueQuery.data?.ads ?? [];
  const queueTotal = queueQuery.data?.total ?? 0;
  const queuePages = Math.max(1, Math.ceil(queueTotal / pageSize));
  const safePage = Math.min(page, queuePages - 1);
  useEffect(() => {
    // Clamp only against REAL data: while a page fetch is in flight
    // the numbers above still describe the previous page.
    if (started && !queueQuery.isPlaceholderData && page !== safePage)
      setPage(safePage);
  }, [started, page, safePage, queueQuery.isPlaceholderData]);

  const [selected, setSelected] = useState<ReadonlySet<number>>(new Set());
  const [previewId, setPreviewId] = useState<number | null>(null);
  const [done, setDone] = useState<{
    count: number;
    version: number;
    skipped: Array<{ id: number; message: string }>;
  } | null>(null);

  // The selection is PER PAGE — the batch on screen: whenever a new
  // page lands (another page, another order, or the refill after a
  // republication), that page starts fully selected, ready to
  // republish. Unchecking ads on the SAME page is left alone: the
  // page's signature does not change, so nothing resets.
  const pageSignature = rows.map((ad) => ad.id).join(",");
  const lastSignatureRef = useRef<string | null>(null);
  useEffect(() => {
    if (!started) return;
    if (lastSignatureRef.current !== pageSignature) {
      lastSignatureRef.current = pageSignature;
      setSelected(new Set(rows.map((ad) => ad.id)));
      setPreviewId(null);
    }
  }, [pageSignature, started]);

  function runSearch() {
    setDone(null);
    setPage(0);
    if (started) void queueQuery.refetch();
    setStarted(true);
  }

  // Page change under the system-wide scroll rules (see pagerGoesUp):
  // the top pager's Próxima, Anterior, page 1 and forward numbers
  // glide to the top of the list; the bottom pager changes in place,
  // except its numbered "1", which glides up too. An in-place change
  // HOLDS the view (see holdScrollPosition).
  function goToQueuePage(
    target: number,
    via: PagerVia,
    from: "top" | "bottom",
    pagerEl: HTMLElement | null,
  ) {
    const next = Math.max(0, Math.min(queuePages - 1, target));
    if (next === safePage) return;
    if (pagerGoesUp(from, via, next, safePage)) {
      setPage(next);
      scrollToListTop(listTopRef.current);
    } else {
      holdPagerInPlace(pagerEl, listTopRef.current);
      setPage(next);
    }
  }

  const republishMutation = useMutation({
    mutationFn: async (ids: number[]) =>
      await api.republishAdsWithNewIdentity({
        storeId: props.storeId,
        ids,
      }),
    onSuccess: (data) => {
      setDone({
        count: data.republished_count,
        version: data.template_version,
        skipped: data.results
          .filter((r) => !r.republished)
          .map((r) => ({ id: r.id, message: r.message })),
      });
      queryClient.invalidateQueries({ queryKey: ["ads"] });
      queryClient.invalidateQueries({ queryKey: ["republish-queue"] });
      queryClient.invalidateQueries({ queryKey: ["republish-count"] });
    },
    onError: () => {},
  });

  const selectedOnPage = rows.filter((ad) => selected.has(ad.id)).length;
  const allSelected = rows.length > 0 && selectedOnPage === rows.length;
  const someSelected = selectedOnPage > 0 && !allSelected;

  function toggleAll() {
    setSelected((prev) => {
      const next = new Set(prev);
      if (allSelected) {
        for (const ad of rows) next.delete(ad.id);
      } else {
        for (const ad of rows) next.add(ad.id);
      }
      return next;
    });
  }

  function toggleOne(id: number) {
    setSelected((prev) => {
      const next = new Set(prev);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });
  }

  const current = props.adTemplate;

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
              className="group flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--header-border)] px-3 py-2 text-sm font-bold"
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
                Republicar com nova identidade
              </h1>
              <p className="truncate text-xs opacity-70">
                Anúncios publicados com a identidade visual desatualizada.
              </p>
            </div>
            <button
              type="button"
              onClick={props.onLogout}
              aria-label="Sair da área do admin"
              className="flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--header-border)] px-3 py-2 text-sm font-bold"
            >
              <LogOut size={16} aria-hidden />
              Sair
            </button>
          </div>
        </div>
      </div>

      <main className="mx-auto w-full max-w-5xl px-4 pt-5 pb-10">
        <div className="flex flex-col gap-4">
          <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
            <h2 className="flex items-center gap-2 text-base font-extrabold">
              <RefreshCw size={19} aria-hidden className="text-[var(--dim)]" />
              Fila de republicação
            </h2>
            <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
              A identidade visual atual é a{" "}
              <strong className="text-[var(--text)]">
                versão {current.version}
              </strong>
              , com o preenchimento em HTML{" "}
              {current.enabled ? "ligado" : "desligado"}. Os anúncios
              publicados com uma identidade diferente continuam no
              Mercado Livre com a versão antiga. Republicar atualiza a
              descrição de cada um para a identidade atual, sem tirar o
              anúncio do ar — e fica registrado no anúncio que ele foi
              republicado com a nova identidade. No MVP a republicação
              no Mercado Livre é simulada, como nas outras telas.
            </p>
            <p className="mt-2 text-sm leading-relaxed text-[var(--dim)]">
              A fila é trabalhada <strong className="text-[var(--text)]">de
              pouco em pouco</strong>: escolha a ordenação no filtro abaixo
              e clique em <strong className="text-[var(--text)]">Buscar
              fila</strong> para trazer os anúncios nessa ordem —{" "}
              {pageSize} por página, o tamanho de cada lote de
              republicação (definido em Configurações → Paginações).
            </p>
          </section>

          {/* The filter row: the "Ordenar por" organizer and the
              search button — entering the page fetches nothing; the
              click brings the queue in the filter's order. This row
              is also the list's RIGHT PLACE (see the scroll rules):
              a page change that goes up lands here, at the filter. */}
          <div
            ref={listTopRef}
            className="flex flex-wrap items-end justify-between gap-3 px-1"
          >
            <SortSelect
              value={sort}
              onChange={setSort}
              ariaLabel="Ordenar a fila de republicação"
            />
            <button
              type="button"
              onClick={runSearch}
              disabled={queueQuery.isFetching}
              className="flex items-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 font-bold text-[var(--accent-ink)] disabled:opacity-60"
            >
              {queueQuery.isFetching ? (
                <Loader2 size={18} aria-hidden className="animate-spin" />
              ) : (
                <Search size={18} aria-hidden />
              )}
              {queueQuery.isFetching
                ? "Buscando a fila…"
                : started
                  ? "Buscar de novo"
                  : "Buscar fila"}
            </button>
          </div>

          {done ? (
            <section
              className="rounded-[var(--radius)] border border-[var(--success-border)] bg-[var(--success-soft)] p-4 "
              aria-live="polite"
            >
              <p className="flex items-start gap-2 text-sm leading-relaxed font-semibold text-[var(--success)] ">
                <BadgeCheck size={17} aria-hidden className="mt-0.5 shrink-0" />
                <span>
                  {done.count}{" "}
                  {done.count === 1
                    ? "anúncio republicado"
                    : "anúncios republicados"}{" "}
                  com a nova identidade (versão {done.version}). O selo
                  de identidade desatualizada saiu dos cartões e o
                  registro da republicação ficou gravado em cada
                  anúncio.
                </span>
              </p>
              {done.skipped.length > 0 ? (
                <ul className="mt-2 list-disc pl-5 text-sm text-[var(--success)] ">
                  {done.skipped.map((s) => (
                    <li key={s.id}>{s.message}</li>
                  ))}
                </ul>
              ) : null}
            </section>
          ) : null}

          {republishMutation.error ? (
            <p className="rounded-[var(--radius)] border border-[var(--danger-border)] bg-[var(--danger-soft)] px-4 py-3 text-sm font-semibold text-[var(--danger)] ">
              Não foi possível republicar. Tente de novo.
            </p>
          ) : null}

          {started && queueQuery.error ? (
            <p className="rounded-[var(--radius)] border border-[var(--danger-border)] bg-[var(--danger-soft)] px-4 py-3 text-sm font-semibold text-[var(--danger)] ">
              A busca da fila falhou. Clique em Buscar de novo para
              tentar outra vez.
            </p>
          ) : null}

          {!started ? (
            <section className="rounded-[var(--radius)] border border-dashed border-[var(--border)] bg-[var(--surface)] p-6 text-center">
              <Search
                size={30}
                aria-hidden
                className="mx-auto text-[var(--dim)]"
              />
              <p className="mt-2 font-bold">Nenhuma busca feita ainda</p>
              <p className="mx-auto mt-1 max-w-md text-sm text-[var(--dim)]">
                Escolha a ordenação no filtro acima e clique em{" "}
                <strong className="text-[var(--text)]">Buscar fila</strong>{" "}
                para trazer os anúncios com a identidade desatualizada —
                {pageSize} por página, para republicar de pouco em
                pouco.
              </p>
            </section>
          ) : queueQuery.isPending ? (
            <>
              <PagerPlaceholder />
              <SkeletonRows count={pageSize} />
              <PagerPlaceholder />
              <AguardePopup />
            </>
          ) : queueTotal === 0 ? (
            <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-6 text-center">
              <CheckCircle2
                size={30}
                aria-hidden
                className="mx-auto text-[var(--success)]"
              />
              <p className="mt-2 font-bold">
                Nenhum anúncio com identidade desatualizada
              </p>
              <p className="mx-auto mt-1 max-w-md text-sm text-[var(--dim)]">
                Todos os anúncios publicados desta conta estão com a
                identidade atual (versão {current.version}). Quando a
                identidade mudar de novo, os publicados com a versão
                anterior aparecem aqui nesta fila.
              </p>
            </section>
          ) : (
            <>
              <div className="flex flex-wrap items-center gap-3 px-1">
                <label className="flex cursor-pointer items-center gap-2 text-sm font-semibold">
                  <input
                    type="checkbox"
                    checked={allSelected}
                    ref={(el) => {
                      if (el) el.indeterminate = someSelected;
                    }}
                    onChange={toggleAll}
                    aria-label="Selecionar todos os anúncios desta página"
                    className="h-5 w-5 shrink-0"
                    style={{ accentColor: "var(--text)" }}
                  />
                  Selecionar todos desta página
                </label>
                <span className="text-sm text-[var(--dim)]">
                  {selectedOnPage} de {rows.length}{" "}
                  {rows.length === 1 ? "anúncio" : "anúncios"}{" "}
                  selecionados nesta página · {queueTotal}{" "}
                  {queueTotal === 1 ? "anúncio" : "anúncios"} na fila
                </span>
              </div>

              <ListPager
                page={safePage}
                pages={queuePages}
                total={queueTotal}
                perPage={pageSize}
                itemLabel="anúncios"
                ariaLabel="Paginação da fila de republicação"
                onGoTo={(p, via, el) => goToQueuePage(p, via, "top", el)}
              />

              <ul className="no-scroll-anchor flex flex-col gap-3">
                {rows.map((ad, i) => {
                  const meta = stageMeta(ad.stage);
                  const StageIcon = meta.icon;
                  const src = photoSrc(ad.photo_key);
                  const publishedVersion = ad.template_version ?? 1;
                  const publishedEnabled = ad.template_enabled ?? true;
                  const previewOpen = previewId === ad.id;
                  const description = adStoredDescription(ad);
                  return (
                    <li
                      key={ad.id}
                      style={
                        {
                          "--enter-delay": `${Math.min(i, 9) * 40}ms`,
                        } as CSSProperties
                      }
                      className="pager-card-enter rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-3"
                    >
                      <div className="flex items-start gap-3">
                        <input
                          type="checkbox"
                          checked={selected.has(ad.id)}
                          onChange={() => toggleOne(ad.id)}
                          aria-label={`Selecionar ${ad.title} para republicar`}
                          className="mt-1 h-5 w-5 shrink-0"
                          style={{ accentColor: "var(--text)" }}
                        />
                        {src ? (
                          <img
                            src={src}
                            alt={`Foto de ${ad.title}`}
                            className="h-16 w-16 shrink-0 rounded-lg bg-white object-contain"
                            loading="lazy"
                          />
                        ) : (
                          <div
                            className="flex h-16 w-16 shrink-0 items-center justify-center rounded-lg bg-[var(--bg)] text-[var(--dim)]"
                            aria-hidden
                          >
                            <ImageOff size={22} />
                          </div>
                        )}
                        <div className="min-w-0 flex-1">
                          <div className="flex items-start justify-between gap-2">
                            <h3 className="line-clamp-2 text-sm leading-snug font-semibold">
                              {ad.title}
                            </h3>
                            <span
                              className={`flex shrink-0 items-center gap-1 rounded-full px-2 py-0.5 text-xs font-bold ${meta.badgeClass}`}
                            >
                              <StageIcon size={13} aria-hidden />
                              {meta.label}
                            </span>
                          </div>
                          <p className="mt-0.5 truncate text-xs text-[var(--dim)]">
                            {[
                              ad.ml_id ? ad.ml_id : null,
                              ad.sku ? `SKU ${ad.sku}` : null,
                              formatPrice(ad.price),
                            ]
                              .filter(Boolean)
                              .join(" · ")}
                          </p>
                          <p className="mt-1.5 inline-flex items-center gap-1 rounded-full bg-[var(--warning-soft)] px-2 py-0.5 text-xs font-bold text-[var(--warning)] ">
                            <AlertTriangle size={12} aria-hidden />
                            Identidade desatualizada
                          </p>
                          <p className="mt-1.5 text-xs leading-relaxed text-[var(--dim)]">
                            Publicado com a identidade versão{" "}
                            {publishedVersion} · HTML{" "}
                            {publishedEnabled ? "ligado" : "desligado"}{" "}
                            → identidade atual: versão {current.version}{" "}
                            · HTML {current.enabled ? "ligado" : "desligado"}
                          </p>
                          <button
                            type="button"
                            onClick={() =>
                              setPreviewId(previewOpen ? null : ad.id)
                            }
                            aria-expanded={previewOpen}
                            className="mt-2 flex items-center gap-1 rounded-full border border-[var(--border)] px-3 py-1.5 text-xs font-semibold"
                          >
                            <Eye size={13} aria-hidden />
                            {previewOpen
                              ? "Ocultar antes/depois"
                              : "Ver antes/depois"}
                          </button>
                        </div>
                      </div>

                      {previewOpen ? (
                        <div className="mt-3 grid grid-cols-1 gap-3 border-t border-[var(--border)] pt-3 md:grid-cols-2">
                          <div>
                            <p className="text-xs font-bold tracking-wide text-[var(--dim)] uppercase">
                              Antes — como está no Mercado Livre
                            </p>
                            <pre className="mt-1.5 rounded-lg bg-[var(--bg)] px-3 py-2.5 font-sans text-sm whitespace-pre-wrap">
                              {description}
                            </pre>
                            <p className="mt-1.5 text-xs leading-relaxed text-[var(--dim)]">
                              {publishedEnabled
                                ? `Este texto saiu envolvido pelo HTML da identidade versão ${publishedVersion} — esse HTML antigo não fica guardado; o texto é o mesmo dos dois lados, o que muda é a identidade em volta dele.`
                                : "Este anúncio saiu só com o texto, sem o HTML da identidade (o preenchimento estava desligado na publicação)."}
                            </p>
                          </div>
                          <div>
                            <p className="text-xs font-bold tracking-wide text-[var(--dim)] uppercase">
                              Depois — com a identidade atual (versão{" "}
                              {current.version})
                            </p>
                            {current.enabled ? (
                              <div className="mt-1.5">
                                <AdHtmlPreview
                                  startOpen
                                  html={buildAdHtml(current, description)}
                                />
                              </div>
                            ) : (
                              <>
                                <pre className="mt-1.5 rounded-lg bg-[var(--bg)] px-3 py-2.5 font-sans text-sm whitespace-pre-wrap">
                                  {description}
                                </pre>
                                <p className="mt-1.5 text-xs leading-relaxed text-[var(--dim)]">
                                  A identidade atual está desligada: ao
                                  republicar, o anúncio fica só com o
                                  texto, sem o HTML.
                                </p>
                              </>
                            )}
                          </div>
                        </div>
                      ) : null}
                    </li>
                  );
                })}
              </ul>

              <ListPager
                page={safePage}
                pages={queuePages}
                total={queueTotal}
                perPage={pageSize}
                itemLabel="anúncios"
                ariaLabel="Paginação da fila de republicação"
                onGoTo={(p, via, el) => goToQueuePage(p, via, "bottom", el)}
              />

              <button
                type="button"
                onClick={() =>
                  republishMutation.mutate(
                    rows
                      .filter((ad) => selected.has(ad.id))
                      .map((ad) => ad.id),
                  )
                }
                disabled={
                  selectedOnPage === 0 || republishMutation.isPending
                }
                className="flex w-full items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-3.5 text-base font-bold text-[var(--accent-ink)] disabled:opacity-50"
              >
                <RefreshCw size={19} aria-hidden />
                {republishMutation.isPending
                  ? "Republicando…"
                  : `Republicar selecionados (${selectedOnPage})`}
              </button>
            </>
          )}
        </div>
      </main>
      <ScreenTutorial storeId={props.storeId} tutorial="republicar" />
    </>
  );
}
