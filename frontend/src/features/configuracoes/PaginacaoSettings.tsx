// The "Paginações" settings: the FOUR SEPARATE page sizes, together
// in one section — the ads cards list's (10, 20 or 50 per page), the
// price-analysis list's own (5, 10 or 15 per page), the reports
// list's own (10, 20 or 50 per page) and the bulk-republish queue's
// own (10, 20 or 50 per page — also the size of each republication
// batch, since the queue is worked one page at a time). Which of
// them shows follows the releases the user already holds (pagination
// has no release of its own): the cards pagination is ALWAYS visible
// (seeing the ads is for everyone — it is not a release), the price
// pagination comes with a price release (validate prices or change
// prices), the reports pagination comes with the reports release
// (view_reports), and the republish pagination comes with the
// identity release (edit_identity); with no price release, only the
// cards pagination shows. Only the store's super user edits —
// everyone else sees the current values read-only. The front asks
// the backend for ONE page at a time (offset + limit), never
// bringing every element.

import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { api } from "../../api/client";

export function PaginationSettings(props: {
  pageSize: number;
  pricePageSize: number;
  reportPageSize: number;
  republishPageSize: number;
  editable: boolean;
  showCards: boolean;
  showPrice: boolean;
  showReports: boolean;
  showRepublish: boolean;
  managerUsername: string;
}) {
  const queryClient = useQueryClient();
  const [savedWhich, setSavedWhich] = useState<
    "cards" | "precos" | "relatorios" | "republicacao" | null
  >(null);
  const mutation = useMutation({
    mutationFn: async (vars: {
      pageSize?: 10 | 20 | 50;
      pricePageSize?: 5 | 10 | 15;
      reportPageSize?: 10 | 20 | 50;
      republishPageSize?: 10 | 20 | 50;
    }) => await api.updateSettings(vars),
    onSuccess: (_data, vars) => {
      setSavedWhich(
        vars.pageSize !== undefined
          ? "cards"
          : vars.reportPageSize !== undefined
            ? "relatorios"
            : vars.republishPageSize !== undefined
              ? "republicacao"
              : "precos",
      );
      queryClient.invalidateQueries({ queryKey: ["settings"] });
      queryClient.invalidateQueries({ queryKey: ["ads"] });
    },
    onError: () => {},
  });

  const sizeButtons = (
    sizes: readonly number[],
    current: number,
    onPick: (n: number) => void,
    ariaLabel: string,
  ) => (
    <div className="mt-1.5 flex gap-2" role="group" aria-label={ariaLabel}>
      {sizes.map((n) => {
        const active = current === n;
        return (
          <button
            key={n}
            type="button"
            aria-pressed={active}
            disabled={mutation.isPending}
            onClick={() => {
              setSavedWhich(null);
              onPick(n);
            }}
            className={`flex-1 rounded-lg border px-3 py-2.5 text-sm font-bold disabled:opacity-60 ${
              active
                ? "border-[var(--text)] bg-[var(--bg)]"
                : "border-[var(--border)]"
            }`}
          >
            {n} por página
          </button>
        );
      })}
    </div>
  );

  return (
    <div aria-label="Configurações de paginação">
      {props.showCards ? (
        <div>
          <p className="block text-xs font-bold tracking-wide text-[var(--dim)] uppercase">
            Lista de anúncios (cards da tela inicial)
          </p>
          {props.editable ? (
            sizeButtons(
              [10, 20, 50],
              props.pageSize,
              (n) =>
                mutation.mutate({ pageSize: n as 10 | 20 | 50 }),
              "Itens por página da lista de anúncios",
            )
          ) : (
            <p className="mt-1.5 text-sm font-semibold">
              {props.pageSize} por página
            </p>
          )}
          {savedWhich === "cards" ? (
            <p className="mt-2 text-sm font-semibold text-emerald-600 dark:text-emerald-400">
              Preferência salva.
            </p>
          ) : null}
        </div>
      ) : null}
      {props.showPrice ? (
        <div className={props.showCards ? "mt-5" : ""}>
          <p className="block text-xs font-bold tracking-wide text-[var(--dim)] uppercase">
            Análise de preços
          </p>
          {props.editable ? (
            sizeButtons(
              [5, 10, 15],
              props.pricePageSize,
              (n) =>
                mutation.mutate({ pricePageSize: n as 5 | 10 | 15 }),
              "Itens por página da análise de preços",
            )
          ) : (
            <p className="mt-1.5 text-sm font-semibold">
              {props.pricePageSize} por página
            </p>
          )}
          {savedWhich === "precos" ? (
            <p className="mt-2 text-sm font-semibold text-emerald-600 dark:text-emerald-400">
              Preferência salva.
            </p>
          ) : null}
        </div>
      ) : null}
      {props.showReports ? (
        <div className={props.showCards || props.showPrice ? "mt-5" : ""}>
          <p className="block text-xs font-bold tracking-wide text-[var(--dim)] uppercase">
            Relatórios
          </p>
          {props.editable ? (
            sizeButtons(
              [10, 20, 50],
              props.reportPageSize,
              (n) =>
                mutation.mutate({ reportPageSize: n as 10 | 20 | 50 }),
              "Itens por página dos relatórios",
            )
          ) : (
            <p className="mt-1.5 text-sm font-semibold">
              {props.reportPageSize} por página
            </p>
          )}
          {savedWhich === "relatorios" ? (
            <p className="mt-2 text-sm font-semibold text-emerald-600 dark:text-emerald-400">
              Preferência salva.
            </p>
          ) : null}
        </div>
      ) : null}
      {props.showRepublish ? (
        <div
          className={
            props.showCards || props.showPrice || props.showReports
              ? "mt-5"
              : ""
          }
        >
          <p className="block text-xs font-bold tracking-wide text-[var(--dim)] uppercase">
            Fila de republicação (nova identidade)
          </p>
          {props.editable ? (
            sizeButtons(
              [10, 20, 50],
              props.republishPageSize,
              (n) =>
                mutation.mutate({ republishPageSize: n as 10 | 20 | 50 }),
              "Itens por página da fila de republicação",
            )
          ) : (
            <p className="mt-1.5 text-sm font-semibold">
              {props.republishPageSize} por página
            </p>
          )}
          {savedWhich === "republicacao" ? (
            <p className="mt-2 text-sm font-semibold text-emerald-600 dark:text-emerald-400">
              Preferência salva.
            </p>
          ) : null}
        </div>
      ) : null}
      {mutation.error ? (
        <p className="mt-2 text-sm text-red-600">
          Não foi possível salvar. Tente de novo.
        </p>
      ) : null}
      {!props.editable ? (
        <p className="mt-3 text-xs leading-relaxed text-[var(--dim)]">
          As paginações são um padrão da conta — quem define é o super
          usuário de controle dela (hoje: {props.managerUsername}).
        </p>
      ) : null}
    </div>
  );
}
