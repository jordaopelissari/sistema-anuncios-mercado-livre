import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { ArrowLeft, CircleDollarSign, ImageOff, Lock, LogOut } from "lucide-react";
import { api } from "../../api/client";
import { formatPrice, formatUpdated, stageMeta, type Ad, type Stage } from "../../components/shared";
import { FIELDS, type Page } from "../../lib/app-helpers";
import { photoSrc } from "../../lib/photos";

export type ReportKind = "abertos" | "publicados" | "pausados" | "finalizados" | "vendas";

export const REPORT_DEFS: Array<{
  key: ReportKind;
  label: string;
  hint: string;
  stages: Stage[];
}> = [
  {
    key: "abertos",
    label: "Abertos",
    hint: "Anúncios em andamento no funil: fotos, cadastro e revisão.",
    stages: ["fotos", "cadastro", "revisao"],
  },
  {
    key: "publicados",
    label: "Publicados",
    hint: "Anúncios no ar no Mercado Livre agora.",
    stages: ["publicado"],
  },
  {
    key: "pausados",
    label: "Pausados",
    hint: "Anúncios temporariamente fora do ar.",
    stages: ["pausado"],
  },
  {
    key: "finalizados",
    label: "Finalizados",
    hint: "Anúncios na etapa final: venda concluída ou encerrados.",
    stages: ["finalizado"],
  },
  {
    key: "vendas",
    label: "Vendas e ganho real",
    hint: "Os finalizados que foram vendidos mesmo, com a taxa descontada.",
    stages: ["finalizado"],
  },
];

export function ReportsPage(props: {
  ads: Ad[];
  canViewAds: boolean;
  salesFeePercent: number;
  canEditMargin: boolean;
  onBack: () => void;
  onLogout: () => void;
}) {
  const queryClient = useQueryClient();
  const [report, setReport] = useState<ReportKind>("abertos");
  const [feeInput, setFeeInput] = useState(
    String(props.salesFeePercent).replace(".", ","),
  );
  const [feeSaved, setFeeSaved] = useState(false);
  const [feeError, setFeeError] = useState<string | null>(null);

  const feeMutation = useMutation({
    mutationFn: async (percent: number) =>
      await api.updateSettings({ salesFeePercent: percent }),
    onSuccess: () => {
      setFeeSaved(true);
      queryClient.invalidateQueries({ queryKey: ["settings"] });
    },
    onError: () =>
      setFeeError("Não foi possível salvar a porcentagem. Tente de novo."),
  });

  function saveFee() {
    const value = Number(feeInput.replace(",", "."));
    if (!Number.isFinite(value) || value < 0 || value > 90) {
      setFeeError("Use uma porcentagem entre 0 e 90.");
      return;
    }
    setFeeError(null);
    setFeeSaved(false);
    feeMutation.mutate(value);
  }

  const def = REPORT_DEFS.find((r) => r.key === report) ?? REPORT_DEFS[0]!;
  const rows = props.ads.filter((ad) => def.stages.includes(ad.stage));
  const fee = props.salesFeePercent;
  const priced = rows.filter((ad) => ad.price != null);
  const totalPrice = priced.reduce((sum, ad) => sum + (ad.price ?? 0), 0);
  const totalFee = totalPrice * (fee / 100);
  const totalGain = totalPrice - totalFee;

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
                Relatórios
              </h1>
              <p className="truncate text-xs opacity-70">
                Escolha o relatório: abertos, publicados, pausados,
                finalizados ou vendas.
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
        {!props.canViewAds ? (
          <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-5">
            <h2 className="flex items-center gap-2 text-base font-extrabold">
              <Lock size={17} aria-hidden />
              Relatórios não liberados
            </h2>
            <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
              Seu usuário não pode ver os anúncios, então os relatórios
              ficam fechados. Quem libera é o admin, nas Configurações, na
              função de usuários e liberações.
            </p>
          </section>
        ) : (
          <div className="flex flex-col gap-4">
            {/* Pick the report. */}
            <div
              className="flex flex-wrap gap-1.5"
              role="group"
              aria-label="Escolher relatório"
            >
              {REPORT_DEFS.map((r) => {
                const count = props.ads.filter((ad) =>
                  r.stages.includes(ad.stage),
                ).length;
                const active = report === r.key;
                return (
                  <button
                    key={r.key}
                    type="button"
                    aria-pressed={active}
                    onClick={() => setReport(r.key)}
                    className={`rounded-full border px-3.5 py-2 text-sm font-bold ${
                      active
                        ? "border-[var(--text)] bg-[var(--text)] text-[var(--bg)]"
                        : "border-[var(--border)] bg-[var(--surface)]"
                    }`}
                  >
                    {r.label}
                    <span className="ml-1.5 opacity-70">{count}</span>
                  </button>
                );
              })}
            </div>

            <p className="text-sm text-[var(--dim)]">{def.hint}</p>

            {report === "vendas" ? (
              <>
                {/* The configurable sale fee behind the real gain. */}
                <section
                  className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4"
                  aria-label="Configurar a porcentagem de taxa de venda"
                >
                  <h2 className="flex items-center gap-2 text-base font-extrabold">
                    <CircleDollarSign size={18} aria-hidden />
                    Taxa de venda (margem)
                  </h2>
                  <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
                    A porcentagem descontada de cada venda (a taxa do
                    Mercado Livre / Mercado Pago) para chegar no ganho real.
                    {props.canEditMargin
                      ? " Você pode alterar — a mudança vale para todo o relatório."
                      : " Só o admin, ou quem tem a liberação de margem, pode alterar."}
                  </p>
                  <div className="mt-3 flex items-end gap-2">
                    <div className="w-36">
                      <label
                        htmlFor="sales-fee-percent"
                        className="block text-xs font-bold tracking-wide uppercase text-[var(--dim)]"
                      >
                        Taxa (%)
                      </label>
                      <input
                        id="sales-fee-percent"
                        aria-label="Taxa de venda em porcentagem"
                        {...FIELDS.updateSettings.salesFeePercent}
                        value={feeInput}
                        onChange={(e) => {
                          setFeeInput(e.target.value);
                          setFeeSaved(false);
                        }}
                        disabled={!props.canEditMargin || feeMutation.isPending}
                        inputMode="decimal"
                        className="mt-1 w-full rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 py-2.5 text-sm disabled:opacity-60"
                      />
                    </div>
                    {props.canEditMargin ? (
                      <button
                        type="button"
                        onClick={saveFee}
                        disabled={feeMutation.isPending}
                        className="rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 font-bold text-[var(--accent-ink)] disabled:opacity-60"
                      >
                        {feeMutation.isPending ? "Salvando…" : "Salvar"}
                      </button>
                    ) : null}
                    {feeSaved ? (
                      <p className="pb-2.5 text-sm font-semibold text-emerald-600 dark:text-emerald-400">
                        Porcentagem salva.
                      </p>
                    ) : null}
                  </div>
                  {feeError ? (
                    <p className="mt-1.5 text-sm text-red-600">{feeError}</p>
                  ) : null}
                </section>

                {/* Sales totals: sold, fees and the real gain. */}
                <section
                  className="grid grid-cols-1 gap-3 sm:grid-cols-3"
                  aria-label="Totais do relatório de vendas"
                >
                  <div className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
                    <p className="text-xs font-bold tracking-wide uppercase text-[var(--dim)]">
                      Total vendido
                    </p>
                    <p className="mt-1 text-2xl font-extrabold">
                      {formatPrice(totalPrice)}
                    </p>
                    <p className="mt-0.5 text-xs text-[var(--dim)]">
                      {priced.length} venda(s) com preço
                    </p>
                  </div>
                  <div className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
                    <p className="text-xs font-bold tracking-wide uppercase text-[var(--dim)]">
                      Taxas ({String(fee).replace(".", ",")}%)
                    </p>
                    <p className="mt-1 text-2xl font-extrabold">
                      {formatPrice(totalFee)}
                    </p>
                    <p className="mt-0.5 text-xs text-[var(--dim)]">
                      Descontado de cada venda
                    </p>
                  </div>
                  <div className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
                    <p className="text-xs font-bold tracking-wide uppercase text-[var(--dim)]">
                      Ganho real
                    </p>
                    <p className="mt-1 text-2xl font-extrabold text-emerald-600 dark:text-emerald-400">
                      {formatPrice(totalGain)}
                    </p>
                    <p className="mt-0.5 text-xs text-[var(--dim)]">
                      Vendido menos as taxas
                    </p>
                  </div>
                </section>
                <p className="text-xs leading-relaxed text-[var(--dim)]">
                  Neste painel, todo anúncio na etapa Finalizado conta
                  como venda concluída neste relatório (mock: a baixa da
                  venda de verdade acontece no Mercado Livre).
                </p>
              </>
            ) : (
              <section
                className="grid grid-cols-2 gap-3"
                aria-label="Totais do relatório"
              >
                <div className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
                  <p className="text-xs font-bold tracking-wide uppercase text-[var(--dim)]">
                    Anúncios
                  </p>
                  <p className="mt-1 text-2xl font-extrabold">{rows.length}</p>
                </div>
                <div className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
                  <p className="text-xs font-bold tracking-wide uppercase text-[var(--dim)]">
                    Soma dos preços
                  </p>
                  <p className="mt-1 text-2xl font-extrabold">
                    {formatPrice(totalPrice)}
                  </p>
                </div>
              </section>
            )}

            {/* The report rows. */}
            {rows.length === 0 ? (
              <p className="rounded-[var(--radius)] border border-dashed border-[var(--border)] px-4 py-8 text-center text-sm text-[var(--dim)]">
                Nenhum anúncio neste relatório por enquanto.
              </p>
            ) : (
              <ul className="flex flex-col gap-2">
                {rows.map((ad) => {
                  const meta = stageMeta(ad.stage);
                  const StageIcon = meta.icon;
                  const feeValue =
                    ad.price != null ? ad.price * (fee / 100) : null;
                  const gainValue =
                    ad.price != null && feeValue != null
                      ? ad.price - feeValue
                      : null;
                  return (
                    <li
                      key={ad.id}
                      className="flex items-center gap-3 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2.5"
                    >
                      {photoSrc(ad.photo_key) ? (
                        <img
                          src={photoSrc(ad.photo_key)!}
                          alt=""
                          className="h-12 w-12 shrink-0 rounded-lg object-cover"
                        />
                      ) : (
                        <span className="flex h-12 w-12 shrink-0 items-center justify-center rounded-lg bg-[var(--bg)] text-[var(--dim)]">
                          <ImageOff size={18} aria-hidden />
                        </span>
                      )}
                      <div className="min-w-0 flex-1">
                        <p className="truncate text-sm font-bold">{ad.title}</p>
                        <p className="mt-0.5 flex flex-wrap items-center gap-x-2 gap-y-0.5 text-xs text-[var(--dim)]">
                          <span
                            className={`inline-flex items-center gap-1 rounded-full px-2 py-0.5 font-bold ${meta.badgeClass}`}
                          >
                            <StageIcon size={11} aria-hidden />
                            {meta.label}
                          </span>
                          {ad.ml_id ? <span>ML {ad.ml_id}</span> : null}
                          <span>
                            atualizado em {formatUpdated(ad.updated_at)}
                          </span>
                        </p>
                      </div>
                      <div className="shrink-0 text-right">
                        <p className="text-sm font-extrabold">
                          {ad.price != null ? formatPrice(ad.price) : "sem preço"}
                        </p>
                        {report === "vendas" && gainValue != null ? (
                          <p className="mt-0.5 text-xs text-[var(--dim)]">
                            taxa {formatPrice(feeValue)} · ganho{" "}
                            <span className="font-bold text-emerald-600 dark:text-emerald-400">
                              {formatPrice(gainValue)}
                            </span>
                          </p>
                        ) : null}
                      </div>
                    </li>
                  );
                })}
              </ul>
            )}
          </div>
        )}
      </main>
    </>
  );
}
