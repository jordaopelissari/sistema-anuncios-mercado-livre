import { useEffect, useState } from "react";
import { KeyRound } from "lucide-react";
import { api } from "../../api/client";
import { FarolAnimated } from "../../components/FarolAnimated";
import { ThemeToggle, useAppearance } from "../../components/ThemeToggle";

export function AccessLinkPage() {
  const [appearance, toggleAppearance] = useAppearance();
  const [token] = useState(() => {
    const raw = window.location.hash.replace(/^#/, "").trim();
    try {
      return decodeURIComponent(raw).trim();
    } catch {
      return raw;
    }
  });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    document.title = "Acesso à empresa — FarolML";
    window.history.replaceState(null, "", window.location.pathname);
  }, []);

  async function enter() {
    if (!token || busy) return;
    setBusy(true);
    setError(null);
    try {
      await api.consumeManagerAccessLink({ token });
      window.location.replace("/?login=1");
    } catch (e) {
      setError(
        e instanceof Error
          ? e.message
          : "Este link de acesso não vale mais. Peça um novo link para o admin da plataforma.",
      );
      setBusy(false);
    }
  }

  return (
    <div className="page-enter flex min-h-dvh flex-col bg-[var(--bg)] text-[var(--text)]">
      <header className="border-b border-[var(--border)] bg-[var(--header-bg)]/95 text-[var(--header-text)]">
        <div className="mx-auto flex h-[72px] w-full max-w-6xl items-center gap-4 px-4 pt-safe sm:px-6">
          <a
            href="/"
            className="flex min-w-0 items-center gap-3"
            aria-label="FarolML — página inicial"
          >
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
          </a>
          <div className="ml-auto shrink-0">
            <ThemeToggle
              appearance={appearance}
              onToggle={toggleAppearance}
            />
          </div>
        </div>
      </header>

      <main className="flex flex-1 items-center justify-center px-4 py-12 sm:px-6">
        <div className="w-full max-w-md rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-6 text-center shadow-sm">
          <FarolAnimated
            size={72}
            className="mx-auto rounded-[calc(var(--radius)*1.25)] shadow-[0_16px_40px_rgb(255_204_0/0.28)] ring-1 ring-black/10"
          />
          <h1 className="mt-5 text-2xl leading-tight font-extrabold tracking-tight">
            Acesso à empresa
          </h1>
          <p className="mt-3 text-sm leading-relaxed text-[var(--dim)]">
            Este link entra uma única vez como super usuário da empresa,
            sem senha. A sessão dura até 1 hora.
          </p>
          {error ? (
            <p
              className="mt-4 rounded-lg bg-[var(--danger-soft)] px-3 py-2.5 text-sm leading-relaxed text-[var(--danger)]"
              role="alert"
            >
              {error}
            </p>
          ) : null}
          <button
            type="button"
            disabled={!token || busy}
            onClick={enter}
            className="mt-6 inline-flex min-h-11 w-full items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-6 py-3.5 text-base font-extrabold text-[var(--accent-ink)] shadow-sm transition-transform duration-200 hover:scale-[1.01] active:scale-95 disabled:opacity-60"
          >
            <KeyRound size={18} aria-hidden />
            {busy ? "Entrando…" : "Entrar na empresa"}
          </button>
          {!token ? (
            <p className="mt-3 text-sm text-[var(--danger)]" role="alert">
              Link incompleto. Peça um novo link para o admin da
              plataforma.
            </p>
          ) : null}
        </div>
      </main>
    </div>
  );
}
