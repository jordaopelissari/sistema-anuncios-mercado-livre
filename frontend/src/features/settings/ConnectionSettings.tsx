import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  AlertTriangle,
  CheckCircle2,
  Fingerprint,
  KeyRound,
  Keyboard,
  LockKeyhole,
  LogOut,
  ScanFace,
  ShieldCheck,
  Smartphone,
} from "lucide-react";
import { api } from "../../api/client";
import type { UserPermissions } from "../../lib/app-helpers";
import { PLANS, planName } from "../plans/plans";
import { startKeycloakAction } from "../../lib/keycloak";

type SecondFactor = "none" | "totp" | "passkey";

function totpPendingKey(username: string) {
  return `farolml-totp-pending:${username}`;
}

function readTotpPending(username: string) {
  try {
    return window.localStorage.getItem(totpPendingKey(username)) === "1";
  } catch {
    return false;
  }
}

function writeTotpPending(username: string, pending: boolean) {
  try {
    if (pending) window.localStorage.setItem(totpPendingKey(username), "1");
    else window.localStorage.removeItem(totpPendingKey(username));
  } catch {
    return;
  }
}

function deviceKind() {
  const agent = navigator.userAgent;
  if (/iPhone|iPad|iPod/i.test(agent)) return "iphone";
  if (/Android/i.test(agent)) return "android";
  return "computer";
}

export function ConnectionSettings(props: {
  storeId: string;
  username: string;
  plan: string;
  permissions: UserPermissions | null;
}) {
  const queryClient = useQueryClient();
  const method = props.permissions?.connection_method ?? "password";
  const [second, setSecond] = useState<SecondFactor>(
    props.permissions?.second_factor ?? "none",
  );
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [confirmRevoke, setConfirmRevoke] = useState(false);
  const [pendingSecond, setPendingSecond] = useState<SecondFactor | null>(null);
  const [totpPending, setTotpPending] = useState(() =>
    readTotpPending(props.username),
  );
  const device = deviceKind();
  const DeviceIcon =
    device === "iphone" ? ScanFace : device === "android" ? Fingerprint : Keyboard;
  const deviceTitle =
    device === "iphone"
      ? "Face ID neste aparelho"
      : device === "android"
        ? "Digital neste Android"
        : "Chave deste computador";
  const deviceText =
    device === "iphone"
      ? "Um toque, Face ID e pronto. A chave fica salva no iCloud e o FarolML nunca vê seu rosto."
      : device === "android"
        ? "Um toque, sua digital e pronto. A chave fica no aparelho e o FarolML nunca vê sua digital."
        : "Confirme com Windows Hello, Touch ID ou uma chave de segurança. Nada de código digitado.";

  const passkeyQuery = useQuery({
    queryKey: ["passkey-status", props.username],
    queryFn: () => api.getPasskeyStatus(),
    enabled: method === "password",
  });
  const passkeyRegistered = passkeyQuery.data?.registered ?? false;
  const passkeyPending =
    second === "passkey" && passkeyQuery.isSuccess && !passkeyRegistered;
  const totpRegistrationPending = second === "totp" && totpPending;

  const mutation = useMutation({
    mutationFn: (next: SecondFactor) =>
      api.saveConnection({
        storeId: props.storeId,
        username: props.username,
        connectionMethod: method,
        secondFactor: next,
      }),
    onSuccess: (_data, next) => {
      setSecond(next);
      setPendingSecond(null);
      writeTotpPending(props.username, next === "totp");
      setTotpPending(next === "totp");
      queryClient.invalidateQueries({ queryKey: ["user-permissions"] });
      setError(null);
      setNotice(
        next === "passkey"
          ? passkeyRegistered
            ? "Biometria é seu segundo fator e já está cadastrada."
            : "Biometria escolhida. Falta concluir o cadastro para ela valer."
          : next === "totp"
            ? "Autenticador escolhido. Falta ligar o aplicativo para ele valer."
            : "Segundo fator removido. Você entra só com e-mail e senha.",
      );
    },
    onError: (e) =>
      setError(
        e instanceof Error ? e.message : "Não foi possível salvar. Tente de novo.",
      ),
  });

  const revokeMutation = useMutation({
    mutationFn: () => api.revokeSessions({ username: props.username }),
    onSuccess: () => {
      setConfirmRevoke(false);
      setNotice("Sessões encerradas. Entre de novo neste aparelho.");
      window.setTimeout(() => window.location.assign("/"), 1200);
    },
    onError: (e) =>
      setError(
        e instanceof Error
          ? e.message
          : "Não foi possível encerrar as sessões agora.",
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
      <div className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
        <p className="text-xs font-bold tracking-wide uppercase text-[var(--dim)]">
          Como você entra
        </p>
        <div className="mt-2 flex items-start gap-3">
          <span className="flex shrink-0 items-center justify-center rounded-full bg-[var(--accent-soft)] p-2.5">
            {method === "google" ? (
              <ShieldCheck size={20} aria-hidden />
            ) : (
              <KeyRound size={20} aria-hidden />
            )}
          </span>
          <span>
            <span className="block text-base font-extrabold">
              {method === "google" ? "Conta Google" : "E-mail e senha"}
            </span>
            <span className="mt-0.5 block text-sm leading-relaxed text-[var(--dim)]">
              {method === "google"
                ? "Você entra com a conta Google deste e-mail. A proteção é a da sua conta Google."
                : "Você entra com o e-mail e a senha do FarolML."}{" "}
              A forma de conexão foi escolhida no cadastro e não troca depois.
            </span>
          </span>
        </div>
        <p className="mt-3 text-sm text-[var(--dim)]">
          Plano atual:{" "}
          <strong className="rounded-full bg-[var(--accent)] px-2.5 py-0.5 text-[var(--accent-ink)]">
            {planName(props.plan)}
          </strong>{" "}
          · {(PLANS.find((p) => p.id === props.plan)?.items ?? []).join(" · ")}
        </p>
      </div>

      {method === "password" ? (
        <>
          {passkeyPending ? (
            <section
              aria-label="Cadastro pendente da biometria"
              className="rounded-[var(--radius)] border border-[var(--warning-border)] bg-[var(--warning-soft)] p-4"
            >
              <p className="flex items-center gap-2 text-base font-extrabold text-[var(--warning)]">
                <AlertTriangle size={20} aria-hidden />
                Cadastro pendente: biometria
              </p>
              <p className="mt-1 text-sm leading-relaxed text-[var(--warning)]">
                Você escolheu a biometria como segundo fator, mas ainda não há
                biometria cadastrada na sua conta. Enquanto não concluir, ela
                não protege a sua entrada.
              </p>
              <button
                type="button"
                onClick={() => void startKeycloakAction("webauthn-register")}
                className="mt-3 flex min-h-11 items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 text-sm font-extrabold text-[var(--accent-ink)]"
              >
                <DeviceIcon size={18} aria-hidden />
                Concluir cadastro da biometria
              </button>
            </section>
          ) : null}
          {totpRegistrationPending ? (
            <section
              aria-label="Cadastro pendente do autenticador"
              className="rounded-[var(--radius)] border border-[var(--warning-border)] bg-[var(--warning-soft)] p-4"
            >
              <p className="flex items-center gap-2 text-base font-extrabold text-[var(--warning)]">
                <AlertTriangle size={20} aria-hidden />
                Cadastro pendente: autenticador
              </p>
              <p className="mt-1 text-sm leading-relaxed text-[var(--warning)]">
                Você escolheu o autenticador como segundo fator, mas ainda não
                confirmou que ligou o aplicativo. Conclua o cadastro para ele
                valer na sua entrada. Depois de ligar, volte aqui e toque em
                “Já liguei o autenticador”.
              </p>
              <div className="mt-3 flex flex-col gap-2.5 sm:flex-row">
                <button
                  type="button"
                  onClick={() => void startKeycloakAction("CONFIGURE_TOTP")}
                  className="flex min-h-11 items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 text-sm font-extrabold text-[var(--accent-ink)]"
                >
                  <Smartphone size={18} aria-hidden />
                  Concluir cadastro do autenticador
                </button>
                <button
                  type="button"
                  onClick={() => {
                    writeTotpPending(props.username, false);
                    setTotpPending(false);
                    setError(null);
                    setNotice("Autenticador ligado. Ele é seu segundo fator.");
                  }}
                  className="flex min-h-11 items-center justify-center gap-2 rounded-[var(--radius)] border border-[var(--warning-border)] px-4 py-2.5 text-sm font-extrabold text-[var(--warning)]"
                >
                  <CheckCircle2 size={18} aria-hidden />
                  Já liguei o autenticador
                </button>
              </div>
            </section>
          ) : null}
          {second !== "totp" ? (
            <section
              aria-label="Biometria"
              className="overflow-hidden rounded-[calc(var(--radius)*1.25)] border border-[var(--accent-strong)]/40 bg-[var(--accent)]/10 p-4 sm:p-5"
            >
              <div className="flex items-start gap-3.5">
                <span className="flex shrink-0 items-center justify-center rounded-2xl bg-[var(--accent)] p-3 text-[var(--accent-ink)] shadow-sm">
                  <DeviceIcon size={26} aria-hidden />
                </span>
                <div className="min-w-0">
                  <h3 className="text-lg leading-tight font-extrabold">
                    {passkeyQuery.isPending
                      ? "Biometria"
                      : passkeyRegistered
                        ? "Biometria já cadastrada"
                        : deviceTitle}
                  </h3>
                  <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
                    {passkeyQuery.isPending
                      ? "Conferindo se este aparelho já tem biometria…"
                      : passkeyQuery.isError
                        ? "Não deu para conferir agora. Se já cadastrou neste aparelho, ela continua valendo; para cadastrar, toque abaixo."
                        : passkeyRegistered
                          ? "Sua conta já tem biometria. Neste aparelho, se ela já foi salva, é só confirmar quando o FarolML pedir. Para outro aparelho, cadastre nele."
                          : deviceText}
                  </p>
                </div>
                {passkeyRegistered ? (
                  <CheckCircle2
                    size={22}
                    aria-hidden
                    className="ml-auto shrink-0 text-[var(--success)]"
                  />
                ) : null}
              </div>
              <button
                type="button"
                onClick={() => void startKeycloakAction("webauthn-register")}
                className="mt-4 flex min-h-12 w-full items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-5 py-3 text-base font-extrabold text-[var(--accent-ink)] shadow-sm transition duration-200 hover:-translate-y-0.5 sm:w-auto"
              >
                <DeviceIcon size={20} aria-hidden />
                {passkeyRegistered
                  ? "Cadastrar em outro aparelho"
                  : device === "iphone"
                    ? "Cadastrar com Face ID"
                    : device === "android"
                      ? "Cadastrar com minha digital"
                      : "Cadastrar neste computador"}
              </button>
              <p className="mt-2.5 text-xs leading-relaxed text-[var(--dim)]">
                Opcional. Você continua podendo entrar com e-mail e senha. Em
                operação sensível, o FarolML pede esta confirmação.
              </p>
            </section>
          ) : null}

          <fieldset>
            <legend className="text-xs font-bold tracking-wide uppercase text-[var(--dim)]">
              Segundo fator: escolha um
            </legend>
            <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
              Atual:{" "}
              <strong className="text-[var(--text)]">
                {second === "passkey"
                  ? passkeyPending
                    ? "biometria (cadastro pendente)"
                    : "biometria"
                  : second === "totp"
                    ? totpRegistrationPending
                      ? "autenticador (cadastro pendente)"
                      : "autenticador"
                    : "nenhum"}
              </strong>
              . Trocar ou remover pede confirmação da sua identidade.
            </p>
            <div className="mt-2 grid gap-2.5 sm:grid-cols-3">
              {(
                [
                  { id: "passkey", icon: Fingerprint, title: "Biometria" },
                  { id: "totp", icon: Smartphone, title: "Autenticador" },
                  { id: "none", icon: KeyRound, title: "Remover" },
                ] as const
              ).map((option) => (
                <button
                  key={option.id}
                  type="button"
                  disabled={mutation.isPending}
                  onClick={() => setPendingSecond(option.id)}
                  aria-pressed={pendingSecond ? pendingSecond === option.id : second === option.id}
                  className={optionClass(pendingSecond ? pendingSecond === option.id : second === option.id)}
                >
                  <option.icon size={18} aria-hidden className="shrink-0" />
                  <span className="text-sm font-extrabold">{option.title}</span>
                </button>
              ))}
            </div>
            {pendingSecond ? (
              <div className="mt-3 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
                <h4 className="text-sm font-extrabold">
                  {pendingSecond === "passkey"
                    ? "Biometria: o jeito mais simples"
                    : pendingSecond === "totp"
                      ? "Autenticador: código de 6 dígitos"
                      : "Sem segundo fator"}
                </h4>
                <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
                  {pendingSecond === "passkey"
                    ? "É a chave que já mora no seu aparelho: Face ID, digital, Windows Hello ou Touch ID. Você confirma olhando ou tocando, sem digitar código e sem pagar nada. Se trocar de aparelho, cadastra a biometria nele."
                    : pendingSecond === "totp"
                      ? "Um aplicativo gratuito, como Google Authenticator, Authy ou 1Password, mostra um código de 6 dígitos que muda a cada 30 segundos. Funciona sem SMS, sem e-mail e sem custo. Guarde o celular com o aplicativo."
                      : "Você entra só com e-mail e senha. É o mais rápido, mas quem descobrir sua senha entra direto. Dá para ligar biometria ou autenticador quando quiser."}
                </p>
                {second !== "none" &&
                pendingSecond !== "none" &&
                second !== pendingSecond ? (
                  <p className="mt-2 text-sm leading-relaxed font-semibold text-[var(--warning)]">
                    Troca, não soma: ao confirmar,{" "}
                    {second === "passkey" ? "a biometria" : "o autenticador"}{" "}
                    deixa de ser seu segundo fator e entra{" "}
                    {pendingSecond === "passkey"
                      ? "a biometria"
                      : "o autenticador"}{" "}
                    no lugar. Depois, conclua o cadastro{" "}
                    {pendingSecond === "passkey" ? "dela" : "dele"} aqui nesta
                    tela.
                  </p>
                ) : null}
                <button
                  type="button"
                  disabled={mutation.isPending || second === pendingSecond}
                  onClick={() => mutation.mutate(pendingSecond)}
                  className="mt-3 flex min-h-11 items-center justify-center rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 text-sm font-extrabold text-[var(--accent-ink)] disabled:opacity-60"
                >
                  {second === pendingSecond
                    ? "Já é seu segundo fator"
                    : pendingSecond === "none"
                      ? "Remover segundo fator"
                      : second !== "none"
                        ? pendingSecond === "passkey"
                          ? "Trocar para biometria"
                          : "Trocar para autenticador"
                        : "Usar este segundo fator"}
                </button>
              </div>
            ) : null}
            <p className="mt-3 text-sm leading-relaxed text-[var(--dim)]">
              Custo zero: nada de SMS ou e-mail como segundo fator. Um ou outro, sem empilhar os dois. Autenticador aceita Google
              Authenticator, Authy, 1Password e qualquer aplicativo de código
              de 6 dígitos.
            </p>
            <div className="mt-3 flex flex-col gap-2.5 sm:flex-row">
              {second !== "passkey" ? (
                <button
                  type="button"
                  onClick={() => void startKeycloakAction("CONFIGURE_TOTP")}
                  className="flex min-h-11 items-center justify-center gap-2 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-4 py-2.5 text-sm font-extrabold"
                >
                  <Smartphone size={18} aria-hidden />
                  Ligar autenticador
                </button>
              ) : null}
              <button
                type="button"
                onClick={() => void startKeycloakAction("UPDATE_PASSWORD")}
                className="flex min-h-11 items-center justify-center gap-2 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-4 py-2.5 text-sm font-extrabold"
              >
                <LockKeyhole size={18} aria-hidden />
                Trocar minha senha
              </button>
            </div>
          </fieldset>
        </>
      ) : (
        <p className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4 text-sm leading-relaxed text-[var(--dim)]">
          Senha, biometria e autenticador ficam na sua conta Google. O FarolML
          não guarda uma senha sua.
        </p>
      )}

      <section
        aria-label="Sessões"
        className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4"
      >
        <h3 className="text-base font-extrabold">Sessões</h3>
        <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
          Perdeu um aparelho ou entrou num computador que não é seu? Encerre
          todas as sessões e entre de novo só onde você confia.
        </p>
        {confirmRevoke ? (
          <div className="mt-3 flex flex-col gap-2.5 sm:flex-row">
            <button
              type="button"
              disabled={revokeMutation.isPending}
              onClick={() => revokeMutation.mutate()}
              className="flex min-h-11 items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--danger)] px-4 py-2.5 text-sm font-extrabold text-white disabled:opacity-60"
            >
              <LogOut size={18} aria-hidden />
              {revokeMutation.isPending
                ? "Encerrando…"
                : "Sim, sair de todos os aparelhos"}
            </button>
            <button
              type="button"
              onClick={() => setConfirmRevoke(false)}
              className="min-h-11 rounded-[var(--radius)] border border-[var(--border)] px-4 py-2.5 text-sm font-extrabold"
            >
              Cancelar
            </button>
          </div>
        ) : (
          <button
            type="button"
            onClick={() => setConfirmRevoke(true)}
            className="mt-3 flex min-h-11 items-center justify-center gap-2 rounded-[var(--radius)] border border-[var(--border)] px-4 py-2.5 text-sm font-extrabold"
          >
            <LogOut size={18} aria-hidden />
            Sair de todos os aparelhos
          </button>
        )}
      </section>

      {error ? (
        <p role="alert" className="text-sm font-semibold text-[var(--danger)]">
          {error}
        </p>
      ) : null}
      {notice ? (
        <p className="text-sm font-semibold text-[var(--success)]">{notice}</p>
      ) : null}
    </div>
  );
}
