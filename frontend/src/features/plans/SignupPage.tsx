import { useEffect, useMemo, useState, type FormEvent } from "react";
import { useMutation, useQuery } from "@tanstack/react-query";
import {
  ArrowLeft,
  CheckCircle2,
  KeyRound,
  Lock,
  ShieldCheck,
  Smartphone,
} from "lucide-react";
import { api } from "../../api/client";
import type { SignupResponse } from "../../api/types";
import { FarolAnimated } from "../../components/FarolAnimated";
import { ThemeToggle } from "../../components/ThemeToggle";
import { TurnstileWidget } from "../../components/TurnstileWidget";
import { getRuntimeConfig } from "../../lib/space-sdk/client";
import type { Appearance } from "../../lib/app-helpers";
import { startKeycloakLogin } from "../../lib/keycloak";
import { PLANS, planName, type PlanId } from "./plans";

type Connection = "google" | "password";
type SecondFactor = "none" | "totp";

function isGoogleEmail(email: string): boolean {
  const domain = email.trim().toLowerCase().split("@")[1] ?? "";
  return domain === "gmail.com" || domain === "googlemail.com";
}

export function SignupPage(props: {
  initialPlan: PlanId;
  appearance: Appearance;
  onToggleAppearance: () => void;
  onBack: () => void;
  onEnterSystem: () => void;
}) {
  const draft = (() => {
    try {
      const raw = sessionStorage.getItem("farolml-signup-draft");
      return raw
        ? (JSON.parse(raw) as {
            plan?: PlanId;
            companyName?: string;
            ownerName?: string;
            email?: string;
            connection?: Connection;
            secondFactor?: SecondFactor;
          })
        : null;
    } catch {
      return null;
    }
  })();
  const paymentReturn = new URLSearchParams(
    window.location.search,
  ).get("payment");
  const [plan, setPlan] = useState<PlanId>(
    draft?.plan ?? props.initialPlan,
  );
  const [companyName, setCompanyName] = useState(
    draft?.companyName ?? "",
  );
  const [ownerName, setOwnerName] = useState(draft?.ownerName ?? "");
  const [email, setEmail] = useState(draft?.email ?? "");
  const [connectionChoice, setConnectionChoice] =
    useState<Connection | null>(draft?.connection ?? null);
  const [secondFactor, setSecondFactor] = useState<SecondFactor>(
    draft?.secondFactor ?? "none",
  );
  const [error, setError] = useState<string | null>(null);
  const [done, setDone] = useState<SignupResponse | null>(null);

  const [turnstileSiteKey, setTurnstileSiteKey] = useState("");
  const [turnstileToken, setTurnstileToken] = useState("");
  const [turnstileReset, setTurnstileReset] = useState(0);

  useEffect(() => {
    let cancelled = false;
    void getRuntimeConfig().then((config) => {
      if (!cancelled) setTurnstileSiteKey(config.turnstileSiteKey ?? "");
    });
    return () => {
      cancelled = true;
    };
  }, []);

  const optionsQuery = useQuery({
    queryKey: ["signup-options"],
    queryFn: () => api.getSignupOptions(),
    retry: false,
  });
  const googleAvailable = optionsQuery.data?.google_sso_available ?? false;
  const journeyReady =
    (optionsQuery.data?.public_enabled ?? false) &&
    (optionsQuery.data?.payment_available ?? false) &&
    ((optionsQuery.data?.email_activation_available ?? false) ||
      googleAvailable);
  const journeyUnavailableMessage = !optionsQuery.data
    ? null
    : !optionsQuery.data.public_enabled
      ? "O cadastro público está temporariamente fechado. Fale com a equipe do FarolML para assinar."
      : !optionsQuery.data.payment_available
        ? "A cobrança dos planos ainda não está liberada. Fale com a equipe do FarolML para assinar."
        : !optionsQuery.data.email_activation_available && !googleAvailable
          ? "O e-mail de ativação ainda não está liberado. Fale com a equipe do FarolML para assinar."
          : null;
  const googleEmail = useMemo(() => isGoogleEmail(email), [email]);

  const connection: Connection =
    connectionChoice ??
    (googleAvailable && googleEmail ? "google" : "password");

  const signupMutation = useMutation({
    mutationFn: async () => {

      const verification = await api.verifySignupPayment({
        email: email.trim().toLowerCase(),
        plan,
      });
      if (!verification.paid) {
        if (optionsQuery.data?.payment_checkout_available) {
          const checkout = await api.createSignupPaymentCheckout({
            email: email.trim().toLowerCase(),
            plan,
            turnstileToken,
          });
          if (checkout.status === "paid" || !checkout.checkout_url)
            throw new Error(
              "Pagamento confirmado. Toque em assinar de novo para criar a loja.",
            );
          sessionStorage.setItem(
            "farolml-signup-draft",
            JSON.stringify({
              plan,
              companyName: companyName.trim(),
              ownerName: ownerName.trim(),
              email: email.trim().toLowerCase(),
              connection,
              secondFactor,
            }),
          );
          window.location.assign(checkout.checkout_url);
          return new Promise<never>(() => {});
        }
        throw new Error(
          "Não encontramos o pagamento deste plano para este e-mail.",
        );
      }
      return api.signup({
        companyName: companyName.trim(),
        ownerName: ownerName.trim(),
        email: verification.email,
        plan,
        connectionMethod: connection,
        secondFactor: connection === "google" ? "none" : secondFactor,
        turnstileToken,
      });
    },
    onSuccess: (data) => {
      sessionStorage.removeItem("farolml-signup-draft");
      setError(null);
      setDone(data);
      window.scrollTo({ top: 0 });
    },
    onError: (e) => {

      setTurnstileReset((n) => n + 1);
      setError(
        e instanceof Error
          ? e.message
          : "Não foi possível concluir o cadastro. Tente de novo.",
      );
    },
  });

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    if (companyName.trim().length < 2)
      return setError("Digite o nome da loja.");
    if (ownerName.trim().length < 2)
      return setError("Digite o nome do responsável pela loja.");
    if (!email.includes("@")) return setError("Digite um e-mail válido.");
    if (!journeyReady)
      return setError(
        journeyUnavailableMessage ??
          "O cadastro ainda não está liberado. Tente de novo em alguns instantes.",
      );
    if (
      connection === "password" &&
      !(optionsQuery.data?.email_activation_available ?? false)
    )
      return setError(
        "O e-mail de ativação ainda não está liberado para cadastro com senha.",
      );
    if (turnstileSiteKey && !turnstileToken)
      return setError("Confirme que você não é um robô para continuar.");
    setError(null);
    signupMutation.mutate();
  }

  const inputClass =
    "mt-1 w-full rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-3.5 py-3 text-base";
  const labelClass =
    "block text-xs font-bold tracking-wide uppercase text-[var(--dim)]";

  return (
    <>
      <header className="sticky top-0 z-30 border-b border-[var(--border)] bg-[var(--header-bg)]/95 text-[var(--header-text)] backdrop-blur">
        <div className="mx-auto flex h-[72px] w-full max-w-6xl items-center gap-4 px-4 pt-safe sm:px-6">
          <button
            type="button"
            onClick={props.onBack}
            className="group flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--header-border)] px-3 py-2 text-sm font-bold"
          >
            <ArrowLeft
              size={16}
              aria-hidden
              className="transition-transform duration-200 group-hover:-translate-x-1"
            />
            Voltar
          </button>
          <span className="flex min-w-0 items-center gap-3">
            <FarolAnimated
              size={44}
              decorative
              className="h-11 w-11 shrink-0 rounded-[var(--radius)]"
            />
            <span className="min-w-0">
              <span className="block truncate text-lg leading-tight font-extrabold tracking-tight">
                FarolML
              </span>
              <span className="block truncate text-xs leading-tight text-[var(--dim)]">
                Preço certo, buy box sob controle
              </span>
            </span>
          </span>
          <span className="ml-auto">
            <ThemeToggle
              appearance={props.appearance}
              onToggle={props.onToggleAppearance}
            />
          </span>
        </div>
      </header>

      <main className="mx-auto w-full max-w-2xl px-4 pt-8 pb-14 sm:px-6">
        {done ? (
          <section
            aria-label="Cadastro concluído"
            className="rounded-[calc(var(--radius)*1.5)] border border-[var(--border)] bg-[var(--surface)] p-6 text-center sm:p-8"
          >
            <CheckCircle2
              size={44}
              aria-hidden
              className="mx-auto text-[var(--success)]"
            />
            <h1 className="mt-4 text-2xl font-extrabold tracking-tight">
              Loja criada, {done.company_name}!
            </h1>
            <p className="mx-auto mt-2 max-w-md text-sm leading-relaxed text-[var(--dim)]">
              Plano <strong className="text-[var(--text)]">{planName(done.plan)}</strong>{" "}
              ativo para <strong className="text-[var(--text)]">{done.email}</strong>.
              {done.connection_method === "google"
                ? " Entre com a sua conta Google — é a mesma do cadastro. Depois, abra Configurações e conecte o Mercado Livre da loja."
                : " Enviamos um e-mail para você confirmar o endereço e criar a sua senha. O link vale por 24 horas; confira também a caixa de spam. Depois de criar a senha, entre e abra Configurações para conectar o Mercado Livre da loja."}
            </p>
            {!done.keycloak_provisioned ? (
              <p
                role="alert"
                className="mx-auto mt-3 max-w-md text-sm font-semibold leading-relaxed text-[var(--danger)]"
              >
                A loja foi registrada, mas o acesso ainda não foi liberado.
                Fale com a equipe do FarolML para concluir a liberação — não
                adianta tentar entrar agora.
              </p>
            ) : null}
            <button
              type="button"
              onClick={() =>
                done.connection_method === "google"
                  ? void startKeycloakLogin({
                      identityProvider: "google",
                      loginHint: done.email,
                    })
                  : props.onEnterSystem()
              }
              className="mt-6 flex w-full items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-6 py-3.5 text-base font-extrabold text-[var(--accent-ink)] sm:w-auto sm:min-w-64"
            >
              <Lock size={17} aria-hidden />
              {done.connection_method === "google"
                ? "Entrar com Google"
                : "Já criei minha senha — acessar"}
            </button>
          </section>
        ) : (
          <>
            <h1 className="text-3xl font-extrabold tracking-tight">
              Assinar o FarolML
            </h1>
            <p className="mt-2 max-w-xl text-base leading-relaxed text-[var(--dim)]">
              Escolha o plano e crie a conta da loja. Você recebe um
              e-mail para criar a senha, entra no painel e conecta o
              Mercado Livre em Configurações.
            </p>

            {paymentReturn === "success" ? (
              <p
                role="status"
                className="mt-6 rounded-[var(--radius)] border border-[var(--success)] bg-[var(--surface)] px-4 py-3 text-sm font-semibold"
              >
                Pagamento recebido pelo Mercado Pago. Confira os dados,
                confirme o captcha e toque em assinar para criar a loja —
                o servidor confere o pagamento aprovado antes de liberar.
              </p>
            ) : paymentReturn === "pending" ? (
              <p
                role="status"
                className="mt-6 rounded-[var(--radius)] border border-[var(--warning-border)] bg-[var(--warning-soft)] px-4 py-3 text-sm font-semibold text-[var(--warning)]"
              >
                Pagamento em análise no Mercado Pago. Aguarde a aprovação
                e toque em assinar de novo com o mesmo e-mail e plano.
              </p>
            ) : paymentReturn === "failure" ? (
              <p
                role="alert"
                className="mt-6 rounded-[var(--radius)] border border-[var(--danger-border)] bg-[var(--danger-soft)] px-4 py-3 text-sm font-semibold text-[var(--danger)]"
              >
                O pagamento não foi concluído. Você pode tentar de novo
                com o mesmo e-mail e plano.
              </p>
            ) : null}

            {journeyUnavailableMessage ? (
              <p
                role="alert"
                className="mt-6 rounded-[var(--radius)] border border-[var(--warning-border)] bg-[var(--warning-soft)] px-4 py-3 text-sm font-semibold text-[var(--warning)]"
              >
                {journeyUnavailableMessage}
              </p>
            ) : null}

            <form onSubmit={handleSubmit} className="mt-7 flex flex-col gap-6">
              <fieldset>
                <legend className={labelClass}>Plano</legend>
                <div className="mt-2 grid gap-3 sm:grid-cols-3">
                  {PLANS.map((p) => (
                    <button
                      key={p.id}
                      type="button"
                      onClick={() => setPlan(p.id)}
                      aria-pressed={plan === p.id}
                      className={`rounded-[var(--radius)] border p-4 text-left transition duration-200 hover:-translate-y-0.5 ${
                        plan === p.id
                          ? "border-[var(--accent-strong)] bg-[var(--accent)]/10"
                          : "border-[var(--border)] bg-[var(--surface)]"
                      }`}
                    >
                      <span className="flex flex-wrap items-center gap-2 text-base font-extrabold">
                        {p.name}
                        {p.popular ? (
                          <span className="rounded-full bg-[var(--accent)] px-2 py-0.5 text-xs font-bold text-[var(--accent-ink)]">
                            Mais escolhido
                          </span>
                        ) : null}
                      </span>
                      <span className="mt-1 block text-2xl font-extrabold tracking-tight">
                        {p.price}
                        <span className="text-sm font-semibold text-[var(--dim)]">
                          {" "}
                          /mês
                        </span>
                      </span>
                      <span className="mt-1 block text-sm leading-relaxed text-[var(--dim)]">
                        {p.tagline}
                      </span>
                    </button>
                  ))}
                </div>
                <ul className="mt-3 space-y-1.5 text-sm leading-relaxed text-[var(--dim)]">
                  {PLANS.find((p) => p.id === plan)?.items.map((item) => (
                    <li key={item} className="flex items-start gap-2">
                      <CheckCircle2
                        size={15}
                        aria-hidden
                        className="mt-0.5 shrink-0 text-[var(--success)]"
                      />
                      {item}
                    </li>
                  ))}
                </ul>
              </fieldset>

              <div className="grid gap-4 sm:grid-cols-2">
                <div>
                  <label htmlFor="signup-company" className={labelClass}>
                    Nome da loja
                  </label>
                  <input
                    id="signup-company"
                    value={companyName}
                    onChange={(e) => setCompanyName(e.target.value)}
                    className={inputClass}
                    autoComplete="organization"
                    placeholder="Ex.: Auto Peças Silva"
                  />
                </div>
                <div>
                  <label htmlFor="signup-owner" className={labelClass}>
                    Responsável
                  </label>
                  <input
                    id="signup-owner"
                    value={ownerName}
                    onChange={(e) => setOwnerName(e.target.value)}
                    className={inputClass}
                    autoComplete="name"
                    placeholder="Seu nome"
                  />
                </div>
              </div>

              <div>
                <label htmlFor="signup-email" className={labelClass}>
                  E-mail
                </label>
                <input
                  id="signup-email"
                  type="email"
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  className={inputClass}
                  autoComplete="email"
                  inputMode="email"
                  placeholder="voce@sualoja.com.br"
                />
                <p className="mt-1.5 text-sm text-[var(--dim)]">
                  É para ele que enviamos o link para confirmar o endereço e criar a sua senha.
                </p>
              </div>

              <fieldset>
                <legend className={labelClass}>Como você vai entrar</legend>
                <div className="mt-2 flex flex-col gap-3">
                  {googleAvailable ? (
                    <button
                      type="button"
                      onClick={() => setConnectionChoice("google")}
                      aria-pressed={connection === "google"}
                      className={`flex w-full items-start gap-3 rounded-[var(--radius)] border p-4 text-left transition duration-200 hover:-translate-y-0.5 ${
                        connection === "google"
                          ? "border-[var(--accent-strong)] bg-[var(--accent)]/10"
                          : "border-[var(--border)] bg-[var(--surface)]"
                      }`}
                    >
                      <span className="flex shrink-0 items-center justify-center rounded-full bg-[var(--accent-soft)] p-2.5">
                        <ShieldCheck size={20} aria-hidden />
                      </span>
                      <span>
                        <span className="flex flex-wrap items-center gap-2 text-base font-extrabold">
                          Entrar com Google
                          {googleEmail ? (
                            <span className="rounded-full bg-[var(--accent)] px-2 py-0.5 text-xs font-bold text-[var(--accent-ink)]">
                              Seu e-mail é Google
                            </span>
                          ) : null}
                        </span>
                        <span className="mt-1 block text-sm leading-relaxed text-[var(--dim)]">
                          Sem senha nova para lembrar: você entra com a
                          conta Google. Esta escolha fica fixa depois do cadastro.
                        </span>
                      </span>
                    </button>
                  ) : null}
                  <button
                    type="button"
                    onClick={() => setConnectionChoice("password")}
                    aria-pressed={connection === "password"}
                    className={`flex w-full items-start gap-3 rounded-[var(--radius)] border p-4 text-left transition duration-200 hover:-translate-y-0.5 ${
                      connection === "password"
                        ? "border-[var(--accent-strong)] bg-[var(--accent)]/10"
                        : "border-[var(--border)] bg-[var(--surface)]"
                    }`}
                  >
                    <span className="flex shrink-0 items-center justify-center rounded-full bg-[var(--accent-soft)] p-2.5">
                      <KeyRound size={20} aria-hidden />
                    </span>
                    <span>
                      <span className="text-base font-extrabold">
                        E-mail e senha
                      </span>
                      <span className="mt-1 block text-sm leading-relaxed text-[var(--dim)]">
                        Você recebe um e-mail para confirmar o endereço
                        e criar a senha. Esta escolha fica fixa depois do cadastro.
                      </span>
                    </span>
                  </button>
                </div>
              </fieldset>

              {connection === "password" ? (
                <>
                  <fieldset>
                    <legend className={labelClass}>
                      Duplo fator (opcional)
                    </legend>
                    <div className="mt-2 grid gap-3 sm:grid-cols-2">
                      {(
                        [
                          {
                            id: "totp",
                            icon: Smartphone,
                            title: "Autenticador",
                            text: "Código de 6 dígitos no Google Authenticator, Authy, 1Password ou outro autenticador.",
                          },
                          {
                            id: "none",
                            icon: KeyRound,
                            title: "Agora não",
                            text: "Só a senha. Dá para ligar depois.",
                          },
                        ] as const
                      ).map((option) => (
                        <button
                          key={option.id}
                          type="button"
                          onClick={() => setSecondFactor(option.id)}
                          aria-pressed={secondFactor === option.id}
                          className={`rounded-[var(--radius)] border p-4 text-left transition duration-200 hover:-translate-y-0.5 ${
                            secondFactor === option.id
                              ? "border-[var(--accent-strong)] bg-[var(--accent)]/10"
                              : "border-[var(--border)] bg-[var(--surface)]"
                          }`}
                        >
                          <option.icon size={20} aria-hidden />
                          <span className="mt-2 block text-base font-extrabold">
                            {option.title}
                          </span>
                          <span className="mt-1 block text-sm leading-relaxed text-[var(--dim)]">
                            {option.text}
                          </span>
                        </button>
                      ))}
                    </div>
                  </fieldset>
                </>
              ) : null}

              {turnstileSiteKey ? (
                <TurnstileWidget
                  siteKey={turnstileSiteKey}
                  appearance={props.appearance}
                  onToken={setTurnstileToken}
                  resetSignal={turnstileReset}
                />
              ) : null}

              {error ? (
                <p
                  role="alert"
                  className="rounded-[var(--radius)] border border-[var(--danger-border)] bg-[var(--danger-soft)] px-4 py-3 text-sm font-semibold text-[var(--danger)]"
                >
                  {error}
                </p>
              ) : null}

              <button
                type="submit"
                disabled={signupMutation.isPending || !journeyReady}
                className="flex w-full items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-6 py-4 text-base font-extrabold text-[var(--accent-ink)] disabled:opacity-60"
              >
                {signupMutation.isPending
                  ? "Aguarde…"
                  : optionsQuery.data?.payment_checkout_available &&
                      paymentReturn !== "success"
                    ? `Pagar e assinar o plano ${planName(plan)}`
                    : `Assinar o plano ${planName(plan)}`}
              </button>
              <p className="text-center text-sm text-[var(--dim)]">
                Sem fidelidade · cancele quando quiser · já tem conta?{" "}
                <button
                  type="button"
                  onClick={props.onEnterSystem}
                  className="font-bold text-[var(--text)] underline"
                >
                  Acessar o sistema
                </button>
              </p>
            </form>
          </>
        )}
      </main>
    </>
  );
}
