import { useState, type FormEvent } from "react";
import { useMutation } from "@tanstack/react-query";
import { ArrowLeft, Lock } from "lucide-react";
import { api } from "../../api/client";
import { FIELDS, type UserRole } from "../../lib/app-helpers";

export function LoginPage(props: {
  onBack: () => void;
  onLoginSuccess: (user: {
    username: string;
    role: UserRole;
    token: string | null;
  }) => void;
}) {
  const [loginName, setLoginName] = useState("");
  const [password, setPassword] = useState("");
  const [error, setError] = useState<string | null>(null);

  // The credentials are verified by the SERVER (api.login): no password
  // is kept or compared in the client — the server answers with the
  // role and a session token, or denies the login.
  const loginMutation = useMutation({
    mutationFn: async (vars: { username: string; password: string }) =>
      await api.login(vars),
    onSuccess: (data) => {
      if (data.ok && data.username && data.role) {
        setError(null);
        props.onLoginSuccess({
          username: data.username,
          role: data.role,
          token: data.token,
        });
        return;
      }
      setError("Usuário ou senha incorretos. Confira e tente de novo.");
    },
    onError: () =>
      setError("Não foi possível entrar agora. Tente de novo."),
  });

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    const name = loginName.trim().toLowerCase();
    if (!name) {
      setError("Digite o usuário para entrar.");
      return;
    }
    if (!password) {
      setError("Digite a senha para entrar.");
      return;
    }
    setError(null);
    loginMutation.mutate({ username: name, password });
  }

  const inputClass =
    "w-full rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 py-2.5 text-sm";
  const labelClass =
    "block text-xs font-bold tracking-wide uppercase text-[var(--dim)]";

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
              className="flex shrink-0 items-center gap-1.5 rounded-full border border-white/25 px-3 py-2 text-sm font-bold"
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
        <form
          onSubmit={handleSubmit}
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
                Cada conta da ferramenta tem as suas publicações, os seus
                usuários e o seu super usuário de controle.
              </p>
            </div>
          </div>

          <div className="mt-5 flex flex-col gap-3.5">
            <div>
              <label htmlFor="admin-user" className={labelClass}>
                Usuário
              </label>
              <input
                id="admin-user"
                {...FIELDS.login.username}
                value={loginName}
                onChange={(e) => setLoginName(e.target.value)}
                autoComplete="username"
                autoCapitalize="none"
                placeholder="admin"
                className={`${inputClass} mt-1`}
              />
            </div>
            <div>
              <label htmlFor="admin-password" className={labelClass}>
                Senha
              </label>
              <input
                id="admin-password"
                {...FIELDS.login.password}
                type="password"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                autoComplete="current-password"
                placeholder="••••••••"
                className={`${inputClass} mt-1`}
              />
            </div>

            {error ? (
              <p className="text-sm text-red-600" role="alert">
                {error}
              </p>
            ) : null}

            <button
              type="submit"
              disabled={loginMutation.isPending}
              className="rounded-[var(--radius)] bg-[var(--accent)] px-4 py-3 text-base font-bold text-[var(--accent-ink)] disabled:opacity-60"
            >
              {loginMutation.isPending ? "Entrando…" : "Entrar"}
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
              (Istranhu: sem liberações). As senhas são conferidas no
              servidor e não ficam guardadas no aplicativo. No sistema
              real, login, cadastro e desativação de usuários ficam no
              Keycloak, com redirecionamento — aqui é o mock do MVP.
            </p>
          </div>
        </form>
      </main>
    </>
  );
}
