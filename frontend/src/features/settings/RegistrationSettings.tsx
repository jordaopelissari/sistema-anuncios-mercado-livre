import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { api } from "../../api/client";
import { START_FIELDS, type StartField } from "../../lib/app-helpers";

export function RegistrationSettings(props: {
  storeId: string;
  startField: StartField;
}) {
  const queryClient = useQueryClient();
  const [savedNote, setSavedNote] = useState(false);
  const mutation = useMutation({
    mutationFn: async (field: StartField) =>
      await api.updateSettings({
        registrationStartField: field,
        storeId: props.storeId,
      }),
    onSuccess: () => {
      setSavedNote(true);
      queryClient.invalidateQueries({ queryKey: ["settings"] });
    },
    onError: () => {},
  });

  return (
    <div aria-label="Configurações da página de cadastro">
      <p className="text-sm text-[var(--dim)]">
        Cada modo muda o fluxo da página de cadastro. Por fotos, o fluxo é o
        completo, com a análise da foto identificando a peça. Por SKU ou
        código de barras, as informações são mais simples e já estão na
        base: a consulta pelo código preenche tudo, sem analisar a foto — a
        foto entra só para preencher o anúncio.
      </p>
      <div
        className="mt-3 flex flex-col gap-2"
        role="group"
        aria-label="Modo de recebimento da página de cadastro"
      >
        {START_FIELDS.map((field) => {
          const active = props.startField === field.key;
          return (
            <button
              key={field.key}
              type="button"
              aria-pressed={active}
              disabled={mutation.isPending}
              onClick={() => {
                setSavedNote(false);
                mutation.mutate(field.key);
              }}
              className={`rounded-lg border px-3 py-2.5 text-left disabled:opacity-60 ${
                active
                  ? "border-[var(--text)] bg-[var(--bg)]"
                  : "border-[var(--border)]"
              }`}
            >
              <span className="flex items-center justify-between gap-2">
                <span className="text-sm font-bold">{field.label}</span>
                {active ? (
                  <span className="text-xs font-bold text-[var(--dim)] uppercase">
                    Atual
                  </span>
                ) : null}
              </span>
              <span className="mt-0.5 block text-xs text-[var(--dim)]">
                {field.hint}
              </span>
            </button>
          );
        })}
      </div>
      {savedNote ? (
        <p className="mt-2 text-sm font-semibold text-[var(--success)] ">
          Preferência salva.
        </p>
      ) : null}
      {mutation.error ? (
        <p className="mt-2 text-sm text-[var(--danger)]">
          Não foi possível salvar. Tente de novo.
        </p>
      ) : null}
    </div>
  );
}
