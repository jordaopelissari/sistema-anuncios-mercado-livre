import { useEffect, useMemo, useRef, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  AlertTriangle,
  ArrowLeft,
  CheckCircle2,
  ImageOff,
  Loader2,
  Lock,
  LogOut,
  ScanSearch,
  Trophy,
} from "lucide-react";
import { api } from "../../api/client";
import type { PriceQueueItem } from "../../api/types";
import {
  AguardePopup,
  ListPager,
  SkeletonRows,
  formatPrice,
  holdPagerInPlace,
  pagerGoesUp,
  scrollToListTop,
  type PagerVia,
} from "../../components/shared";
import { parsePriceInput } from "../anuncios/ad-helpers";
import { photoSrc } from "../../lib/photos";
import { ScreenTutorial } from "../tutorial/ScreenTutorial";

// Análise de preços redesenhada (2026-12-17): a API do Mercado Livre
// não entrega preço de concorrente nem mediana. Produto novo em
// catálogo é diagnosticado pela disputa da buy box (price_to_win);
// usado/avulso, pelo comportamento do próprio anúncio (dias, visitas,
// perguntas, vendas). Duas filas, cada item com o motivo escrito.
// A correção de preço continua existindo, com aprovação humana.

type QueueKind = "catalog" | "review";

const SEVERITY_META: Record<
  PriceQueueItem["severity"],
  { label: string; className: string }
> = {
  high: {
    label: "Precisa de ação",
    className: "bg-[var(--danger-soft)] text-[var(--danger)] ",
  },
  attention: {
    label: "Atenção",
    className:
      "bg-[var(--warning-soft)] text-[var(--warning)] ",
  },
  ok: {
    label: "Sem sinal de problema",
    className:
      "bg-[var(--success-soft)] text-[var(--success)] ",
  },
};

const COMPETITION_LABEL: Record<string, string> = {
  winning: "Ganhando o destaque",
  competing: "Perdendo a buy box",
  sharing_first_place: "Dividindo o primeiro lugar",
  listed: "Listado, fora da disputa",
};

export function PriceAnalysisPage(props: {
  storeId: string;
  canChangePrice: boolean;
  pageSize: number;
  onBack: () => void;
  onLogout: () => void;
}) {
  const queryClient = useQueryClient();
  const [queue, setQueue] = useState<QueueKind>("catalog");
  const [page, setPage] = useState(0);
  const [edits, setEdits] = useState<Record<number, string>>({});
  const [results, setResults] = useState<
    Record<number, { ml_updated: boolean; message: string }>
  >({});
  const listRef = useRef<HTMLDivElement | null>(null);
  const pageSize = props.pageSize;

  const queuesQuery = useQuery({
    queryKey: ["price-queues", props.storeId],
    queryFn: () => api.getPriceQueues({ storeId: props.storeId }),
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
      queryClient.invalidateQueries({ queryKey: ["price-queues"] });
      queryClient.invalidateQueries({ queryKey: ["ads"] });
    },
    onError: () => {},
  });

  const catalogQueue = queuesQuery.data?.catalog_queue ?? [];
  const reviewQueue = queuesQuery.data?.review_queue ?? [];
  const items = queue === "catalog" ? catalogQueue : reviewQueue;
  const pages = Math.max(1, Math.ceil(items.length / pageSize));
  const safePage = Math.min(page, pages - 1);
  const pageItems = items.slice(
    safePage * pageSize,
    safePage * pageSize + pageSize,
  );

  const summary = useMemo(
    () => ({
      losing: catalogQueue.filter((i) => i.severity === "high").length,
      winning: catalogQueue.filter(
        (i) => i.competition?.status === "winning",
      ).length,
      reviewAction: reviewQueue.filter((i) => i.severity !== "ok").length,
      total: catalogQueue.length + reviewQueue.length,
    }),
    [catalogQueue, reviewQueue],
  );

  // Prefill the new-price field with the suggested price (winning
  // price in the catalog, reference price in review); never clobber
  // what the user already typed.
  useEffect(() => {
    setEdits((prev) => {
      const next = { ...prev };
      let changed = false;
      for (const item of [...catalogQueue, ...reviewQueue]) {
        if (item.suggested_price != null && next[item.id] === undefined) {
          next[item.id] = item.suggested_price
            .toFixed(2)
            .replace(".", ",");
          changed = true;
        }
      }
      return changed ? next : prev;
    });
  }, [catalogQueue, reviewQueue]);

  function switchQueue(next: QueueKind) {
    setQueue(next);
    setPage(0);
  }

  function goToPage(
    target: number,
    via: PagerVia,
    from: "top" | "bottom",
    pagerEl: HTMLElement | null,
  ) {
    const next = Math.max(0, Math.min(pages - 1, target));
    if (next === safePage) return;
    if (pagerGoesUp(from, via, next, safePage)) {
      setPage(next);
      scrollToListTop(listRef.current, 8);
    } else {
      holdPagerInPlace(pagerEl, listRef.current);
      setPage(next);
    }
  }

  function correctionsFor(
    list: PriceQueueItem[],
  ): Array<{ id: number; price: number }> {
    const out: Array<{ id: number; price: number }> = [];
    for (const item of list) {
      const value = parsePriceInput(edits[item.id] ?? "");
      if (value != null && value > 0 && value !== item.price)
        out.push({ id: item.id, price: value });
    }
    return out;
  }

  const pageCorrections = correctionsFor(pageItems);

  return (
    <>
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
                Análise de preços
              </h1>
              <p className="truncate text-xs opacity-70">
                Disputa de catálogo e revisão do próprio anúncio.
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
              <ScanSearch size={19} aria-hidden className="text-[var(--dim)]" />
              Como o preço é avaliado agora
            </h2>
            <p className="mt-1 text-sm text-[var(--dim)]">
              Produto novo ligado a uma ficha do catálogo disputa o
              destaque da página: a fila mostra quem está ganhando, quem
              está perdendo e qual é o preço pra ganhar. Produto usado ou
              avulso não tem disputa — o diagnóstico vem do próprio
              anúncio: dias publicado, visitas, perguntas e vendas.
              {queuesQuery.data?.local_integration
                ? " Você está vendo dados de exemplo, sem consulta ao Mercado Livre agora."
                : ""}
            </p>
            <div className="mt-3">
              <button
                type="button"
                onClick={() => void queuesQuery.refetch()}
                disabled={queuesQuery.isFetching}
                className="flex items-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 font-bold text-[var(--accent-ink)] disabled:opacity-60"
              >
                {queuesQuery.isFetching ? (
                  <Loader2 size={18} aria-hidden className="animate-spin" />
                ) : (
                  <ScanSearch size={18} aria-hidden />
                )}
                Atualizar diagnóstico
              </button>
            </div>
            {queuesQuery.error ? (
              <p className="mt-2 text-sm text-[var(--danger)]">
                A consulta falhou. Tente de novo.
              </p>
            ) : null}
          </section>

          {queuesQuery.isPending ? (
            <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
              <SkeletonRows count={pageSize} framed={false} />
              <AguardePopup />
            </section>
          ) : (
            <>
              <section
                className="grid grid-cols-2 gap-3 sm:grid-cols-4"
                aria-label="Resumo do diagnóstico"
              >
                {[
                  { label: "Perdendo a buy box", value: summary.losing },
                  { label: "Ganhando o destaque", value: summary.winning },
                  {
                    label: "Revisão com sinal",
                    value: summary.reviewAction,
                  },
                  { label: "Anúncios avaliados", value: summary.total },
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

              <div
                className="grid grid-cols-2 gap-2"
                role="tablist"
                aria-label="Filas de preço"
              >
                {(
                  [
                    {
                      kind: "catalog" as QueueKind,
                      label: `Disputa de catálogo (${catalogQueue.length})`,
                    },
                    {
                      kind: "review" as QueueKind,
                      label: `Revisão de preço (${reviewQueue.length})`,
                    },
                  ]
                ).map((tab) => (
                  <button
                    key={tab.kind}
                    type="button"
                    role="tab"
                    aria-selected={queue === tab.kind}
                    onClick={() => switchQueue(tab.kind)}
                    className={
                      queue === tab.kind
                        ? "rounded-[var(--radius)] bg-[var(--accent)] px-4 py-3 font-bold text-[var(--accent-ink)]"
                        : "rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-4 py-3 font-bold"
                    }
                  >
                    {tab.label}
                  </button>
                ))}
              </div>

              <section
                ref={listRef}
                className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4"
              >
                <p className="text-sm text-[var(--dim)]">
                  {queue === "catalog"
                    ? "Anúncios novos ligados a ficha do catálogo, ordenados por quem precisa de ação primeiro."
                    : "Usados e avulsos avaliados pelo próprio comportamento: visita e pergunta sem venda indicam provável preço alto."}
                </p>
                <div className="mt-3">
                  <ListPager
                    page={safePage}
                    pages={pages}
                    total={items.length}
                    perPage={pageSize}
                    itemLabel="anúncios"
                    ariaLabel="Paginação da fila de preços"
                    onGoTo={(target, via, el) =>
                      goToPage(target, via, "top", el)
                    }
                  />
                </div>
                <div className="mt-3 flex flex-col gap-3">
                  {pageItems.length === 0 ? (
                    <p className="flex items-center gap-2 text-sm text-[var(--dim)]">
                      <CheckCircle2 size={17} aria-hidden />
                      Nenhum anúncio nesta fila.
                    </p>
                  ) : (
                    pageItems.map((item) => (
                      <PriceQueueCard
                        key={item.id}
                        item={item}
                        canChangePrice={props.canChangePrice}
                        edit={edits[item.id] ?? ""}
                        result={results[item.id]}
                        applying={applyMutation.isPending}
                        onEdit={(value) =>
                          setEdits((prev) => ({ ...prev, [item.id]: value }))
                        }
                        onApply={() => {
                          const value = parsePriceInput(
                            edits[item.id] ?? "",
                          );
                          if (value != null && value > 0)
                            applyMutation.mutate([
                              { id: item.id, price: value },
                            ]);
                        }}
                      />
                    ))
                  )}
                </div>
                <div className="mt-3">
                  <ListPager
                    page={safePage}
                    pages={pages}
                    total={items.length}
                    perPage={pageSize}
                    itemLabel="anúncios"
                    ariaLabel="Paginação da fila de preços"
                    onGoTo={(target, via, el) =>
                      goToPage(target, via, "bottom", el)
                    }
                  />
                </div>
                {props.canChangePrice && pageCorrections.length > 0 ? (
                  <button
                    type="button"
                    disabled={applyMutation.isPending}
                    onClick={() => applyMutation.mutate(pageCorrections)}
                    className="mt-3 flex w-full items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-3 font-bold text-[var(--accent-ink)] disabled:opacity-60"
                  >
                    {applyMutation.isPending ? (
                      <Loader2
                        size={18}
                        aria-hidden
                        className="animate-spin"
                      />
                    ) : null}
                    Aplicar correções desta página ({pageCorrections.length})
                  </button>
                ) : null}
              </section>
            </>
          )}
        </div>
      </main>
      <ScreenTutorial
        storeId={props.storeId}
        tutorial={queue === "catalog" ? "precos-catalogo" : "precos-revisao"}
      />
    </>
  );
}

function PriceQueueCard(props: {
  item: PriceQueueItem;
  canChangePrice: boolean;
  edit: string;
  result?: { ml_updated: boolean; message: string };
  applying: boolean;
  onEdit: (value: string) => void;
  onApply: () => void;
}) {
  const { item } = props;
  const severity = SEVERITY_META[item.severity];
  const src = photoSrc(item.photo_key);
  const competition = item.competition;
  return (
    <article className="rounded-[var(--radius)] border border-[var(--border)] p-3">
      <div className="flex gap-3">
        {src ? (
          <img
            src={src}
            alt=""
            className="h-16 w-16 shrink-0 rounded-lg object-cover"
          />
        ) : (
          <div className="flex h-16 w-16 shrink-0 items-center justify-center rounded-lg bg-[var(--surface)] text-[var(--dim)]">
            <ImageOff size={20} aria-hidden />
          </div>
        )}
        <div className="min-w-0 flex-1">
          <div className="flex flex-wrap items-center gap-2">
            <h3 className="min-w-0 flex-1 truncate font-bold">{item.title}</h3>
            <span
              className={`rounded-full px-2 py-0.5 text-xs font-bold ${severity.className}`}
            >
              {severity.label}
            </span>
          </div>
          <p className="mt-1 text-sm text-[var(--dim)]">{item.reason}</p>
          <p className="mt-1 flex flex-wrap gap-x-3 gap-y-1 text-xs text-[var(--dim)]">
            <span>Seu preço: {formatPrice(item.price)}</span>
            {competition ? (
              <>
                <span className="inline-flex items-center gap-1">
                  <Trophy size={12} aria-hidden />
                  {COMPETITION_LABEL[competition.status] ??
                    competition.status}
                </span>
                {competition.price_to_win != null ? (
                  <span>
                    Preço pra ganhar: {formatPrice(competition.price_to_win)}
                  </span>
                ) : null}
                <span>
                  Visitas da página:{" "}
                  {Math.round(competition.visit_share * 100)}%
                </span>
                {competition.boosts.length > 0 ? (
                  <span>Falta: {competition.boosts.join(", ")}</span>
                ) : null}
                {competition.winner_seller ? (
                  <span>Destaque: {competition.winner_seller}</span>
                ) : null}
              </>
            ) : (
              <>
                <span>{item.days_published} dias publicado</span>
                <span>{item.visits} visitas</span>
                <span>{item.questions} pergunta(s)</span>
                <span>{item.sales_count} venda(s)</span>
                <span>{item.condition === "usado" ? "Usado" : "Novo"}</span>
              </>
            )}
          </p>
        </div>
      </div>

      {item.severity !== "ok" ? (
        <div className="mt-3 flex flex-wrap items-end gap-2">
          <label className="flex flex-col gap-1 text-xs font-bold text-[var(--dim)]">
            Novo preço
            <input
              value={props.edit}
              onChange={(e) => props.onEdit(e.target.value)}
              disabled={!props.canChangePrice}
              inputMode="decimal"
              placeholder="0,00"
              className="w-36 rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm font-bold disabled:opacity-60"
            />
          </label>
          {props.canChangePrice ? (
            <button
              type="button"
              disabled={props.applying}
              onClick={props.onApply}
              className="flex items-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
            >
              <AlertTriangle size={15} aria-hidden />
              Corrigir preço
            </button>
          ) : (
            <p className="flex items-center gap-1.5 text-xs text-[var(--dim)]">
              <Lock size={13} aria-hidden />
              Sem liberação para mudar preço.
            </p>
          )}
          {item.suggested_price != null ? (
            <p className="text-xs text-[var(--dim)]">
              Referência: {formatPrice(item.suggested_price)}
            </p>
          ) : null}
        </div>
      ) : null}
      {props.result ? (
        <p
          className={
            props.result.ml_updated
              ? "mt-2 text-sm text-[var(--success)] "
              : "mt-2 text-sm text-[var(--danger)]"
          }
        >
          {props.result.message}
        </p>
      ) : null}
    </article>
  );
}
