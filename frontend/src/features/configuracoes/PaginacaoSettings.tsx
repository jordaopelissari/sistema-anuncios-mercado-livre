// A ÚNICA configuração de paginação do sistema, centralizada aqui
// nas Configurações: a lista de cards do painel. Não existe área de
// "Publicações" — nem tela, nem bloco de recentes, nem liberação:
// os cards do painel já mostram tudo, com filtros por etapa e busca.

import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { api } from "../../api/client";
import type { PageSize, PaginationConfig } from "../../components/shared";

// A configuração de paginação: quantos cards a lista do painel traz
// por página (10, 20 ou 50). O front pede ao backend SÓ os elementos
// da página — a primeira página com offset 0 e limit = este tamanho,
// a próxima com offset = tamanho, e assim por diante — em vez de
// trazer todos os elementos e fatiar na tela. É um padrão da conta,
// definido pelo super usuário dela, e vale para a lista inteira
// (os filtros por etapa e a busca também são aplicados no backend,
// antes de paginar).
export function PaginationSettings(props: { config: PaginationConfig }) {
  const queryClient = useQueryClient();
  const [savedNote, setSavedNote] = useState(false);
  const mutation = useMutation({
    mutationFn: async (vars: { pageSize?: PageSize }) =>
      await api.updateSettings(vars),
    onSuccess: () => {
      setSavedNote(true);
      queryClient.invalidateQueries({ queryKey: ["settings"] });
      queryClient.invalidateQueries({ queryKey: ["ads"] });
    },
    onError: () => {},
  });

  return (
    <div aria-label="Configuração de paginação da lista de cards">
      <p className="text-sm leading-relaxed text-[var(--dim)]">
        Aqui você escolhe quantos cards a lista do painel traz por
        página: o painel pede ao servidor só os elementos da página
        (offset e limit), sem trazer todos de uma vez. É o único lugar
        de paginação do sistema.
      </p>
      <p className="mt-3 block text-xs font-bold tracking-wide text-[var(--dim)] uppercase">
        Itens por página
      </p>
      <div
        className="mt-1.5 flex gap-2"
        role="group"
        aria-label="Quantidade de itens por página da lista de cards"
      >
        {([10, 20, 50] as const).map((n) => {
          const active = props.config.page_size === n;
          return (
            <button
              key={n}
              type="button"
              aria-pressed={active}
              disabled={mutation.isPending}
              onClick={() => {
                setSavedNote(false);
                mutation.mutate({ pageSize: n });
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
      {savedNote ? (
        <p className="mt-2 text-sm font-semibold text-emerald-600 dark:text-emerald-400">
          Preferência salva — a lista do painel já pagina assim.
        </p>
      ) : null}
      {mutation.error ? (
        <p className="mt-2 text-sm text-red-600">
          Não foi possível salvar. Tente de novo.
        </p>
      ) : null}
    </div>
  );
}
