import { useState } from "react";
import { ArrowLeft, Lock } from "lucide-react";
import { forgotPasswordUrl, startKeycloakLogin } from "../../lib/keycloak";

// Login via Keycloak (etapa 32).
//
// Não há mais formulário de usuário/senha neste front: o botão abaixo
// leva para a página de login do Keycloak (realm MP-IA), que autentica
// e devolve o navegador para o front com um código — o App troca o
// código pelo token e abre a sessão. "Esqueci minha senha" abre a
// página de redefinição do Keycloak, que envia o e-mail de recuperação
// (SMTP do Keycloak; em dev, o MailHog em http://localhost:8025).

export function LoginPage(props: { onBack: () => void }) {
  const [error, setError] = useState<string | null>(null);
  const [redirecting, setRedirecting] = useState(false);

  async function handleEnter() {
    setError(null);
    setRedirecting(true);
    try {
      await startKeycloakLogin();
    } catch {
      setRedirecting(false);
      setError("Não foi possível abrir a página de login. Tente de novo.");
    }
  }

  async function handleForgotPassword() {
    try {
      window.location.assign(await forgotPasswordUrl());
    } catch {
      setError("Não foi possível abrir a recuperação de senha. Tente de novo.");
    }
  }

  return (
    <>
      {/* Top bar — same pattern as the admin pages, scrolls with the page. */}
      <div className="bg-[var(--header-bg)] text-[var(--header-text)]">
        <div className="mx-auto w-full max-w-5xl px-4 pt-safe pb-5">
          <div className="mt-4 flex items-center gap-3">
            <button
              type="button"
              onClick={props.onBack}
              aria-label="Voltar à página inicial"
              className="flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--header-border)] px-3 py-2 text-sm font-bold"
            >
              <ArrowLeft size={16} aria-hidden />
              Início
            </button>
            <div className="min-w-0">
              <h1 className="truncate text-lg leading-tight font-extrabold">
                Área logada
              </h1>
              <p className="truncate text-xs opacity-70">
                Entre para abrir a ferramenta de publicações.
              </p>
            </div>
          </div>
        </div>
      </div>

      <main className="mx-auto w-full max-w-5xl px-4 pt-8 pb-10">
        <div
          className="mx-auto w-full max-w-md rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-5"
          aria-label="Entrar na área logada"
        >
          <div className="flex items-center gap-3">
            <span className="flex h-11 w-11 shrink-0 items-center justify-center rounded-full bg-[var(--bg)]">
              <Lock size={20} aria-hidden />
            </span>
            <div>
              <h2 className="text-base font-extrabold">Entrar na ferramenta</h2>
              <p className="text-xs text-[var(--dim)]">
                O login é feito na página do Keycloak — usuário e senha não
                passam por este aplicativo.
              </p>
            </div>
          </div>

          <div className="mt-5 flex flex-col gap-3.5">
            {error ? (
              <p className="text-sm text-[var(--danger)]" role="alert">
                {error}
              </p>
            ) : null}

            <button
              type="button"
              onClick={handleEnter}
              disabled={redirecting}
              className="rounded-[var(--radius)] bg-[var(--accent)] px-4 py-3 text-base font-bold text-[var(--accent-ink)] disabled:opacity-60"
            >
              {redirecting ? "Abrindo o login…" : "Entrar com Keycloak"}
            </button>

            <button
              type="button"
              onClick={handleForgotPassword}
              className="text-center text-sm font-semibold text-[var(--accent-strong)] underline"
            >
              Esqueci minha senha
            </button>

            <p className="text-center text-xs leading-relaxed text-[var(--dim)]">
              Acessos do MVP: <strong>admin</strong> (administra a
              ferramenta e as contas, sem entrar nas publicações delas),{" "}
              <strong>otavio</strong> (União Auto Peças: é o super usuário
              de controle — faz as liberações; cadastra e publica, sem
              mexer em preços), <strong>jordao</strong> (União: só vê os
              produtos), <strong>douglas</strong> (Istranhu Auto Peças: é o
              super usuário de controle — faz as liberações; vê os
              produtos e mexe no banner) e <strong>joao</strong>{" "}
              (Istranhu: sem liberações). As senhas ficam no Keycloak e
              não ficam guardadas no aplicativo. Quem esqueceu a senha
              recebe o e-mail de recuperação do Keycloak.
            </p>
          </div>
        </div>
      </main>
    </>
  );
}
