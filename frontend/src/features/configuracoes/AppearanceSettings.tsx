import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { api } from "../../api/client";
import { APPEARANCES, type Appearance } from "../../lib/app-helpers";

export function AppearanceSettings(props: { appearance: Appearance }) {
  const queryClient = useQueryClient();
  const [savedNote, setSavedNote] = useState(false);
  const mutation = useMutation({
    mutationFn: async (mode: Appearance) =>
      await api.updateSettings({ appearance: mode }),
    onSuccess: () => {
      setSavedNote(true);
      queryClient.invalidateQueries({ queryKey: ["settings"] });
    },
    onError: () => {},
  });

  return (
    <div aria-label="Configurações de aparência do painel">
      <p className="text-sm text-[var(--dim)]">
        Escolha o visual do admin: claro (padrão FarolML) ou preto. A troca
        vale para todas as páginas e fica salva.
      </p>
      <div
        className="mt-3 grid grid-cols-2 gap-2"
        role="group"
        aria-label="Escolher aparência do painel"
      >
        {APPEARANCES.map((mode) => {
          const active = props.appearance === mode.key;
          return (
            <button
              key={mode.key}
              type="button"
              aria-pressed={active}
              disabled={mutation.isPending}
              onClick={() => {
                setSavedNote(false);
                mutation.mutate(mode.key);
              }}
              className={`rounded-lg border px-3 py-2.5 text-left disabled:opacity-60 ${
                active
                  ? "border-[var(--text)] bg-[var(--bg)]"
                  : "border-[var(--border)]"
              }`}
            >
              <span className="flex items-center gap-2">
                <span
                  className={`h-5 w-5 shrink-0 rounded-full border border-black/25 ${mode.swatchClass}`}
                  aria-hidden
                />
                <span className="text-sm font-bold">{mode.label}</span>
                {active ? (
                  <span className="ml-auto text-xs font-bold text-[var(--dim)] uppercase">
                    Atual
                  </span>
                ) : null}
              </span>
              <span className="mt-1 block text-xs text-[var(--dim)]">
                {mode.hint}
              </span>
            </button>
          );
        })}
      </div>
      {savedNote ? (
        <p className="mt-2 text-sm font-semibold text-emerald-600 dark:text-emerald-400">
          Aparência salva.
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
