import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { api } from "../../api/client";

export function PaginationSettings(props: {
  storeId: string;
  pageSize: number;
  pricePageSize: number;
  reportPageSize: number;
  republishPageSize: number;
  catalogPageSize: number;
  editable: boolean;
  showCards: boolean;
  showPrice: boolean;
  showReports: boolean;
  showRepublish: boolean;
  showCatalog: boolean;
  managerUsername: string;
}) {
  const queryClient = useQueryClient();
  const [savedWhich, setSavedWhich] = useState<
    "cards" | "prices" | "reports" | "republish" | "catalog" | null
  >(null);
  const mutation = useMutation({
    mutationFn: async (vars: {
      pageSize?: 10 | 20 | 50;
      pricePageSize?: 5 | 10 | 15;
      reportPageSize?: 10 | 20 | 50;
      republishPageSize?: 10 | 20 | 50;
      catalogPageSize?: 5 | 10 | 15;
    }) => await api.updateSettings({ ...vars, storeId: props.storeId }),
    onSuccess: (_data, vars) => {
      setSavedWhich(
        vars.pageSize !== undefined
          ? "cards"
          : vars.reportPageSize !== undefined
            ? "reports"
            : vars.republishPageSize !== undefined
              ? "republish"
              : vars.catalogPageSize !== undefined
                ? "catalog"
                : "prices",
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
            <p className="mt-2 text-sm font-semibold text-[var(--success)] ">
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
          {savedWhich === "prices" ? (
            <p className="mt-2 text-sm font-semibold text-[var(--success)] ">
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
          {savedWhich === "reports" ? (
            <p className="mt-2 text-sm font-semibold text-[var(--success)] ">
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
          {savedWhich === "republish" ? (
            <p className="mt-2 text-sm font-semibold text-[var(--success)] ">
              Preferência salva.
            </p>
          ) : null}
        </div>
      ) : null}
      {props.showCatalog ? (
        <div
          className={
            props.showCards ||
            props.showPrice ||
            props.showReports ||
            props.showRepublish
              ? "mt-5"
              : ""
          }
        >
          <p className="block text-xs font-bold tracking-wide text-[var(--dim)] uppercase">
            Busca de fichas do catálogo
          </p>
          {props.editable ? (
            sizeButtons(
              [5, 10, 15],
              props.catalogPageSize,
              (n) =>
                mutation.mutate({ catalogPageSize: n as 5 | 10 | 15 }),
              "Itens por página da busca de fichas do catálogo",
            )
          ) : (
            <p className="mt-1.5 text-sm font-semibold">
              {props.catalogPageSize} por página
            </p>
          )}
          {savedWhich === "catalog" ? (
            <p className="mt-2 text-sm font-semibold text-[var(--success)] ">
              Preferência salva.
            </p>
          ) : null}
        </div>
      ) : null}
      {mutation.error ? (
        <p className="mt-2 text-sm text-[var(--danger)]">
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
