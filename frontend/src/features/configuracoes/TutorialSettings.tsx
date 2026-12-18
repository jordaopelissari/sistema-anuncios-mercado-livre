import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { Check, GraduationCap, Loader2 } from "lucide-react";
import { api } from "../../api/client";
import {
  ALL_TUTORIAL_PREFERENCE_KEYS,
  tutorialPreferenceKey,
} from "../tutorial/ScreenTutorial";

// Mensagens de tutorial: cada tela explica como funciona ao entrar,
// com "não mostrar de novo" por usuário. Aqui a pessoa reabilita
// TODAS de uma vez — inclusive a explicação da disputa de catálogo —
// para ver as explicações de novo ao entrar em cada tela. É a mesma
// preferência por usuário dos popups, só com o valor de volta a "0".
export function TutorialSettings(props: { storeId: string }) {
  const queryClient = useQueryClient();
  const [done, setDone] = useState(false);

  const resetMutation = useMutation({
    mutationFn: async () => {
      for (const key of ALL_TUTORIAL_PREFERENCE_KEYS) {
        await api.setPreference({ storeId: props.storeId, key, value: "0" });
      }
    },
    onSuccess: () => {
      setDone(true);
      // Todas voltam — menos a desta tela agora: ela reaparece na
      // próxima entrada nas Configurações, não por cima do clique.
      void queryClient.invalidateQueries({
        predicate: (query) =>
          query.queryKey[0] === "preference" &&
          query.queryKey[2] !== tutorialPreferenceKey("configuracoes"),
      });
    },
  });

  return (
    <div className="flex flex-col gap-3">
      <p className="text-sm leading-relaxed text-[var(--dim)]">
        Cada tela do painel mostra uma explicação curta de como funciona
        quando você entra nela. Se você marcou{" "}
        <strong className="text-[var(--text)]">
          “não mostrar de novo”
        </strong>{" "}
        em alguma, ela não aparece mais — reabilite aqui para ver todas
        de novo, uma em cada tela.
      </p>
      <div>
        <button
          type="button"
          disabled={resetMutation.isPending}
          onClick={() => {
            setDone(false);
            resetMutation.mutate();
          }}
          className="flex min-h-12 w-full items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-3 font-extrabold text-[var(--accent-ink)] disabled:opacity-60 sm:w-auto"
        >
          {resetMutation.isPending ? (
            <Loader2 size={17} aria-hidden className="animate-spin" />
          ) : (
            <GraduationCap size={17} aria-hidden />
          )}
          {resetMutation.isPending
            ? "Reabilitando…"
            : "Reabilitar todas as mensagens de tutorial"}
        </button>
      </div>
      {done ? (
        <p className="flex items-start gap-2 rounded-lg bg-[var(--success-soft)] px-3 py-2.5 text-sm font-semibold text-[var(--success)]">
          <Check size={16} aria-hidden className="mt-0.5 shrink-0" />
          Pronto: as explicações voltam a aparecer ao entrar em cada
          tela.
        </p>
      ) : null}
      {resetMutation.isError ? (
        <p role="alert" className="text-sm font-semibold text-[var(--danger)]">
          Não foi possível reabilitar agora. Tente de novo.
        </p>
      ) : null}
    </div>
  );
}
