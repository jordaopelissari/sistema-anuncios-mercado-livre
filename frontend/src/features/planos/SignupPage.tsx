import { useEffect, useMemo, useState, type FormEvent } from "react";
import { useMutation, useQuery } from "@tanstack/react-query";
import {
  ArrowLeft,
  CheckCircle2,
  Fingerprint,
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

// Cadastro público (botão Assinar da home — Jordao, 2026-12-17):
// nome da loja, responsável, e-mail, plano e forma de conexão. Antes
// de criar, consulta a verificação de pagamento (hoje o backend
// sempre entende como pago e devolve o e-mail cadastrado; o checkout
// real entra nesse gancho sem mudar esta tela). Se o e-mail é conta
// Google, oferece entrar com Google (SSO); senão, e-mail e senha +
// duplo fator à escolha (autenticador, biometria ou nenhum — ninguém
// é obrigado para assinar). Tela pública: sem tutorial popup (ele é
// por usuário logado), a explicação vai no próprio formulário.

type Connection = "google" | "password";
type SecondFactor = "none" | "totp" | "passkey";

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
  const [plan, setPlan] = useState<PlanId>(props.initialPlan);
  const [companyName, setCompanyName] = useState("");
  const [ownerName, setOwnerName] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [connectionChoice, setConnectionChoice] =
    useState<Connection | null>(null);
  const [secondFactor, setSecondFactor] = useState<SecondFactor>("none");
  const [error, setError] = useState<string | null>(null);
  const [done, setDone] = useState<SignupResponse | null>(null);
  // Captcha Turnstile: só existe com site key no config.json
  // (produção). Sem chave, cadastro como antes (dev).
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
  const googleEmail = useMemo(() => isGoogleEmail(email), [email]);
  // Conta Google + SSO ligado: Google vem pré-escolhido, mas a pessoa
  // pode trocar para e-mail e senha. Sem SSO, a porta é a senha.
  const connection: Connection =
    connectionChoice ??
    (googleAvailable && googleEmail ? "google" : "password");

  const signupMutation = useMutation({
    mutationFn: async () => {
      // Primeiro a verificação de pagamento: a loja nasce para o
      // e-mail que ela devolve.
      const verification = await api.verifySignupPayment({
        email: email.trim().toLowerCase(),
        plan,
      });
      if (!verification.paid)
        throw new Error(
          "Não encontramos o pagamento deste plano para este e-mail.",
        );
      return api.signup({
        companyName: companyName.trim(),
        ownerName: ownerName.trim(),
        email: verification.email,
        password: connection === "google" ? "" : password,
        plan,
        connectionMethod: connection,
        secondFactor: connection === "google" ? "none" : secondFactor,
        turnstileToken,
      });
    },
    onSuccess: (data) => {
      setError(null);
      setDone(data);
      window.scrollTo({ top: 0 });
    },
    onError: (e) => {
      // Token do captcha é de uso único: gera outro para a
      // próxima tentativa, senão o backend recusa o mesmo token.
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
    if (connection === "password" && password.length < 8)
      return setError("A senha precisa de pelo menos 8 caracteres.");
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
                ? " Entre com a sua conta Google — é a mesma do cadastro."
                : done.second_factor === "totp"
                  ? " No primeiro acesso, o sistema pede para ligar o autenticador que você escolheu."
                  : done.second_factor === "passkey"
                    ? " No primeiro acesso, o sistema pede para cadastrar a sua biometria."
                    : " Entre com o seu e-mail e a senha que você criou."}
            </p>
            {!done.keycloak_provisioned ? (
              <p className="mx-auto mt-3 max-w-md text-sm leading-relaxed text-[var(--dim)]">
                Se o acesso ainda não abrir, aguarde alguns instantes e
                tente de novo — a conta está sendo preparada.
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
                : "Acessar o sistema"}
            </button>
          </section>
        ) : (
          <>
            <h1 className="text-3xl font-extrabold tracking-tight">
              Assinar o FarolML
            </h1>
            <p className="mt-2 max-w-xl text-base leading-relaxed text-[var(--dim)]">
              Crie a conta da sua loja em um minuto: escolha o plano,
              como você vai entrar e pronto — sem fidelidade.
            </p>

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
                  É com ele que você entra e recebe o reset de senha.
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
                          conta Google, com a proteção que ela já tem.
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
                        Você cria a senha aqui e, se quiser, liga um
                        duplo fator — sem obrigação.
                      </span>
                    </span>
                  </button>
                </div>
              </fieldset>

              {connection === "password" ? (
                <>
                  <div>
                    <label htmlFor="signup-password" className={labelClass}>
                      Senha
                    </label>
                    <input
                      id="signup-password"
                      type="password"
                      value={password}
                      onChange={(e) => setPassword(e.target.value)}
                      className={inputClass}
                      autoComplete="new-password"
                      placeholder="Pelo menos 8 caracteres"
                    />
                  </div>
                  <fieldset>
                    <legend className={labelClass}>
                      Duplo fator (opcional)
                    </legend>
                    <div className="mt-2 grid gap-3 sm:grid-cols-3">
                      {(
                        [
                          {
                            id: "totp",
                            icon: Smartphone,
                            title: "Autenticador",
                            text: "Código de 6 dígitos no Google Authenticator.",
                          },
                          {
                            id: "passkey",
                            icon: Fingerprint,
                            title: "Biometria",
                            text: "Digital ou rosto do celular/computador.",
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
                disabled={signupMutation.isPending}
                className="flex w-full items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-6 py-4 text-base font-extrabold text-[var(--accent-ink)] disabled:opacity-60"
              >
                {signupMutation.isPending
                  ? "Criando a sua loja…"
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
