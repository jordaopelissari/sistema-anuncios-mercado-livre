import { useEffect, useMemo, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { AlertTriangle, ArrowLeft, Check, CheckCircle2, ImageOff, ListChecks, Loader2, Lock, LogOut, ScanSearch } from "lucide-react";
import { api } from "../../api/client";
import { formatPrice } from "../../components/shared";
import { parsePriceInput } from "../anuncios/ad-helpers";
import { PriceFixCard } from "./PriceFixCard";
import { FIX_PAGE_SIZE, LIST_PAGE_SIZES, deviationLabel, priceStatusMeta, type PriceItem } from "./price-helpers";
import { type Page } from "../../lib/app-helpers";
import { photoSrc } from "../../lib/photos";

export function PriceAnalysisPage(props: {
  storeId: string;
  canChangePrice: boolean;
  onBack: () => void;
  onLogout: () => void;
}) {
  const queryClient = useQueryClient();
  const [started, setStarted] = useState(false);
  const [analyzing, setAnalyzing] = useState(false);
  const [fixPage, setFixPage] = useState(0);
  const [listPage, setListPage] = useState(0);
  const [pageSize, setPageSize] = useState<number>(10);
  const [edits, setEdits] = useState<Record<number, string>>({});
  const [results, setResults] = useState<
    Record<number, { ml_updated: boolean; message: string }>
  >({});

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
  const wrongItems = useMemo(
    () => items.filter((i) => i.status !== "ok"),
    [items],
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

  const fixPages = Math.max(1, Math.ceil(wrongItems.length / FIX_PAGE_SIZE));
  const safeFixPage = Math.min(fixPage, fixPages - 1);
  const fixItems = wrongItems.slice(
    safeFixPage * FIX_PAGE_SIZE,
    safeFixPage * FIX_PAGE_SIZE + FIX_PAGE_SIZE,
  );

  const listPages = Math.max(1, Math.ceil(items.length / pageSize));
  const safeListPage = Math.min(listPage, listPages - 1);
  const listItems = items.slice(
    safeListPage * pageSize,
    safeListPage * pageSize + pageSize,
  );

  function runAnalysis() {
    setStarted(true);
    setAnalyzing(true);
    setFixPage(0);
    setListPage(0);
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
              aria-label="Voltar ao painel"
              className="flex shrink-0 items-center gap-1.5 rounded-full border border-white/25 px-3 py-2 text-sm font-bold"
            >
              <ArrowLeft size={16} aria-hidden />
              Painel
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
            <p className="py-10 text-center text-[var(--dim)]">
              Buscando os preços e as medianas de mercado…
            </p>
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

              {/* Correction queue — at most 5 editable at a time */}
              <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <h2 className="flex items-center gap-2 text-base font-extrabold">
                    <AlertTriangle size={19} aria-hidden className="text-amber-500" />
                    Fila de correção ({wrongItems.length})
                  </h2>
                  {wrongItems.length > 0 ? (
                    <p className="text-xs text-[var(--dim)]">
                      Editando {fixItems.length} de {wrongItems.length} ·
                      página {safeFixPage + 1} de {fixPages}
                    </p>
                  ) : null}
                </div>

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
                    <ul className="mt-3 flex flex-col gap-3">
                      {fixItems.map((item) => (
                        <PriceFixCard
                          key={item.id}
                          item={item}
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

                    <div className="mt-4 flex flex-col gap-2 sm:flex-row sm:items-center">
                      <button
                        type="button"
                        onClick={() => applyMutation.mutate(pageCorrections)}
                        disabled={
                          !props.canChangePrice ||
                          applyMutation.isPending ||
                          pageCorrections.length === 0
                        }
                        className="flex items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-3 font-bold text-[var(--accent-ink)] disabled:opacity-60 sm:flex-1"
                      >
                        {applyMutation.isPending ? (
                          <Loader2 size={18} aria-hidden className="animate-spin" />
                        ) : (
                          <Check size={18} aria-hidden />
                        )}
                        Enviar correções desta tela ({pageCorrections.length})
                      </button>
                      <div className="flex gap-2">
                        <button
                          type="button"
                          onClick={() => setFixPage((p) => Math.max(0, p - 1))}
                          disabled={safeFixPage === 0}
                          className="flex-1 rounded-[var(--radius)] border border-[var(--border)] px-4 py-3 font-semibold disabled:opacity-40 sm:flex-none"
                        >
                          Anteriores
                        </button>
                        <button
                          type="button"
                          onClick={() =>
                            setFixPage((p) => Math.min(fixPages - 1, p + 1))
                          }
                          disabled={safeFixPage >= fixPages - 1}
                          className="flex-1 rounded-[var(--radius)] border border-[var(--border)] px-4 py-3 font-semibold disabled:opacity-40 sm:flex-none"
                        >
                          Próximos 5
                        </button>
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
              </section>

              {/* Full analyzed list — configurable page size */}
              <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <h2 className="flex items-center gap-2 text-base font-extrabold">
                    <ListChecks size={19} aria-hidden className="text-[var(--dim)]" />
                    Todos os anúncios analisados
                  </h2>
                  <label className="flex items-center gap-2 text-sm text-[var(--dim)]">
                    Mostrar
                    <select
                      aria-label="Quantidade de anúncios por página"
                      value={pageSize}
                      onChange={(e) => {
                        setPageSize(Number(e.target.value));
                        setListPage(0);
                      }}
                      className="rounded-full border border-[var(--border)] bg-[var(--surface)] px-2 py-1.5 text-sm font-medium text-[var(--text)]"
                    >
                      {LIST_PAGE_SIZES.map((size) => (
                        <option key={size} value={size}>
                          {size} por página
                        </option>
                      ))}
                    </select>
                  </label>
                </div>

                <ul className="mt-3 flex flex-col divide-y divide-[var(--border)]">
                  {listItems.map((item) => {
                    const meta = priceStatusMeta(item.status);
                    const src = photoSrc(item.photo_key);
                    return (
                      <li key={item.id} className="flex items-center gap-3 py-2.5">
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

                <div className="mt-3 flex items-center justify-between gap-2">
                  <p className="text-xs text-[var(--dim)]">
                    Página {safeListPage + 1} de {listPages} · {items.length}{" "}
                    anúncios
                  </p>
                  <div className="flex gap-2">
                    <button
                      type="button"
                      onClick={() => setListPage((p) => Math.max(0, p - 1))}
                      disabled={safeListPage === 0}
                      className="rounded-full border border-[var(--border)] px-3 py-1.5 text-sm font-semibold disabled:opacity-40"
                    >
                      Anterior
                    </button>
                    <button
                      type="button"
                      onClick={() =>
                        setListPage((p) => Math.min(listPages - 1, p + 1))
                      }
                      disabled={safeListPage >= listPages - 1}
                      className="rounded-full border border-[var(--border)] px-3 py-1.5 text-sm font-semibold disabled:opacity-40"
                    >
                      Próxima
                    </button>
                  </div>
                </div>
              </section>
            </>
          ) : null}
        </div>
      </main>
    </>
  );
}
