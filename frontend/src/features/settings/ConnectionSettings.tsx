import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { Fingerprint, KeyRound, ShieldCheck, Smartphone } from "lucide-react";
import { api } from "../../api/client";
import type { UserPermissions } from "../../lib/app-helpers";
import { PLANS, planName } from "../plans/plans";
import { startPasskeyRegistration } from "../../lib/keycloak";

export function ConnectionSettings(props: {
  storeId: string;
  username: string;
  plan: string;
  permissions: UserPermissions | null;
}) {
  const queryClient = useQueryClient();
  const [method, setMethod] = useState(
    props.permissions?.connection_method ?? "password",
  );
  const [second, setSecond] = useState(
    props.permissions?.second_factor ?? "none",
  );
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const mutation = useMutation({
    mutationFn: () =>
      api.saveConnection({
        storeId: props.storeId,
        username: props.username,
        connectionMethod: method,
        secondFactor: method === "google" ? "none" : second,
      }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ["user-permissions"] });
      setError(null);
      setNotice(
        method === "google"
          ? "Pronto: no próximo acesso, entre com a sua conta Google."
          : second === "totp"
            ? "Pronto: no próximo acesso, o sistema pede para ligar o autenticador."
            : second === "passkey"
              ? "Pronto: no próximo acesso, o sistema pede para cadastrar a sua biometria."
              : "Pronto: você entra só com e-mail e senha.",
      );
    },
    onError: (e) =>
      setError(
        e instanceof Error ? e.message : "Não foi possível salvar. Tente de novo.",
      ),
  });

  const optionClass = (active: boolean) =>
    `flex w-full items-start gap-3 rounded-[var(--radius)] border p-3.5 text-left transition duration-200 hover:-translate-y-0.5 ${
      active
        ? "border-[var(--accent-strong)] bg-[var(--accent)]/10"
        : "border-[var(--border)] bg-[var(--surface)]"
    }`;

  return (
    <div className="flex flex-col gap-5">
      <div>
        <p className="text-sm leading-relaxed">
          Plano atual:{" "}
          <strong className="rounded-full bg-[var(--accent)] px-2.5 py-0.5 text-[var(--accent-ink)]">
            {planName(props.plan)}
          </strong>
        </p>
        <ul className="mt-2 space-y-1 text-sm leading-relaxed text-[var(--dim)]">
          {(PLANS.find((p) => p.id === props.plan)?.items ?? []).map(
            (item) => (
              <li key={item}>· {item}</li>
            ),
          )}
        </ul>
        {props.plan !== "complete" ? (
          <p className="mt-2 text-sm font-semibold text-[var(--accent-strong)]">
            Funções dos planos acima aparecem bloqueadas nas telas —
            suba de plano para liberar.
          </p>
        ) : null}
      </div>

      <fieldset>
        <legend className="text-xs font-bold tracking-wide uppercase text-[var(--dim)]">
          Como você entra
        </legend>
        <div className="mt-2 flex flex-col gap-2.5">
          <button
            type="button"
            onClick={() => setMethod("google")}
            aria-pressed={method === "google"}
            className={optionClass(method === "google")}
          >
            <ShieldCheck size={19} aria-hidden className="mt-0.5 shrink-0" />
            <span>
              <span className="block text-sm font-extrabold">
                Entrar com Google
              </span>
              <span className="block text-sm text-[var(--dim)]">
                Com a conta Google do seu e-mail, sem senha nova.
              </span>
            </span>
          </button>
          <button
            type="button"
            onClick={() => setMethod("password")}
            aria-pressed={method === "password"}
            className={optionClass(method === "password")}
          >
            <KeyRound size={19} aria-hidden className="mt-0.5 shrink-0" />
            <span>
              <span className="block text-sm font-extrabold">
                E-mail e senha
              </span>
              <span className="block text-sm text-[var(--dim)]">
                A senha da conta, com duplo fator se você quiser.
              </span>
            </span>
          </button>
        </div>
      </fieldset>

      {method === "password" ? (
        <fieldset>
          <legend className="text-xs font-bold tracking-wide uppercase text-[var(--dim)]">
            Duplo fator (opcional)
          </legend>
          <div className="mt-2 grid gap-2.5 sm:grid-cols-3">
            {(
              [
                { id: "totp", icon: Smartphone, title: "Autenticador" },
                { id: "passkey", icon: Fingerprint, title: "Biometria" },
                { id: "none", icon: KeyRound, title: "Nenhum" },
              ] as const
            ).map((option) => (
              <button
                key={option.id}
                type="button"
                onClick={() => setSecond(option.id)}
                aria-pressed={second === option.id}
                className={optionClass(second === option.id)}
              >
                <option.icon size={18} aria-hidden className="shrink-0" />
                <span className="text-sm font-extrabold">{option.title}</span>
              </button>
            ))}
          </div>
          <p className="mt-3 text-sm leading-relaxed text-[var(--dim)]">
            Passkey é opcional: você continua entrando com e-mail e senha
            ou Google. Com passkey cadastrada, operações sensíveis pedem
            confirmação com a sua biometria ou chave de segurança.
          </p>
          <button
            type="button"
            onClick={() => void startPasskeyRegistration()}
            className="mt-3 flex items-center gap-2 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-4 py-2.5 text-sm font-extrabold transition duration-200 hover:-translate-y-0.5"
          >
            <Fingerprint size={18} aria-hidden />
            Cadastrar passkey agora
          </button>
        </fieldset>
      ) : null}

      {error ? (
        <p role="alert" className="text-sm font-semibold text-[var(--danger)]">
          {error}
        </p>
      ) : null}
      {notice ? (
        <p className="text-sm font-semibold text-[var(--success)]">{notice}</p>
      ) : null}
      <button
        type="button"
        disabled={mutation.isPending}
        onClick={() => mutation.mutate()}
        className="w-full rounded-[var(--radius)] bg-[var(--accent)] px-5 py-3 text-sm font-extrabold text-[var(--accent-ink)] disabled:opacity-60 sm:w-auto"
      >
        {mutation.isPending ? "Salvando…" : "Salvar forma de conexão"}
      </button>
    </div>
  );
}
