import { useEffect, useState } from "react";
import { ArrowLeft } from "lucide-react";
import { FarolAnimated } from "../../components/FarolAnimated";
import { ThemeToggle, useAppearance } from "../../components/ThemeToggle";

/* Página pública de erro (Jordao, 2026-12-18): destino de quem cai
   em caminho bloqueado ou inexistente — a regra do WAF que fecha o
   console master do Keycloak (auth.farolml.com.br/admin e
   /realms/master) redireciona para https://www.farolml.com.br/erro
   em vez de mostrar a página genérica da Cloudflare, e qualquer
   rota desconhecida do front cai aqui também (ver main.tsx).
   Mesma identidade da home pública: tema escuro por padrão com o
   botão sol/lua, farol girando, amarelo #ffcc00. Nenhuma chamada
   autenticada: esta tela nem monta o App, então não há 401.
   Mostra o erro e volta sozinha para a home em 5 segundos
   (Jordao, 2026-12-18), com a contagem visível e o botão para
   quem não quer esperar. */
const REDIRECT_SECONDS = 5;

export function ErrorPage() {
  const [appearance, toggleAppearance] = useAppearance();
  const [secondsLeft, setSecondsLeft] = useState(REDIRECT_SECONDS);

  useEffect(() => {
    document.title = "Página não encontrada — FarolML";
  }, []);

  // Contagem regressiva para a home: um tique por segundo e, ao
  // zerar, redirect substituindo esta página no histórico (voltar
  // no navegador não cai de novo no erro). O timer é limpo ao sair
  // da página — inclusive no clique do botão, que desmonta a tela.
  useEffect(() => {
    if (secondsLeft <= 0) {
      window.location.replace("/");
      return;
    }
    const timer = window.setTimeout(
      () => setSecondsLeft((s) => s - 1),
      1000,
    );
    return () => window.clearTimeout(timer);
  }, [secondsLeft]);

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
        <div className="w-full max-w-md text-center">
          <FarolAnimated
            size={88}
            className="mx-auto rounded-[calc(var(--radius)*1.25)] shadow-[0_16px_40px_rgb(255_204_0/0.28)] ring-1 ring-black/10"
          />
          <p className="mt-6 inline-flex items-center rounded-full bg-[var(--accent-soft)] px-3 py-1 text-xs font-extrabold tracking-wide uppercase">
            Erro 404
          </p>
          <h1 className="mt-4 text-3xl leading-[1.15] font-extrabold tracking-tight sm:text-4xl">
            O farol não encontrou esta página.
          </h1>
          <p className="mt-3 text-base leading-relaxed text-[var(--dim)]">
            O endereço que você tentou abrir não existe ou não está
            disponível. Confira o link ou volte para a página inicial.
          </p>
          <a
            href="/"
            className="mt-7 inline-flex min-h-11 items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-6 py-3.5 text-base font-extrabold text-[var(--accent-ink)] shadow-sm transition-transform duration-200 hover:scale-[1.02] active:scale-95"
          >
            <ArrowLeft size={18} aria-hidden />
            Voltar para a página inicial
          </a>
          <p
            className="mt-5 text-sm text-[var(--dim)]"
            role="status"
            aria-live="polite"
          >
            Você será redirecionado em{" "}
            <strong className="text-[var(--text)]">
              {secondsLeft} {secondsLeft === 1 ? "segundo" : "segundos"}
            </strong>
            …
          </p>
          <div
            className="mx-auto mt-3 h-1 w-40 overflow-hidden rounded-full bg-[var(--border)]"
            aria-hidden
          >
            <div
              className="h-full rounded-full bg-[var(--accent)] motion-safe:transition-[width] motion-safe:duration-1000 motion-safe:ease-linear"
              style={{
                width: `${(secondsLeft / REDIRECT_SECONDS) * 100}%`,
              }}
            />
          </div>
        </div>
      </main>

      <footer className="px-4 pb-safe text-center">
        <p className="pb-6 text-xs text-[var(--dim)]">
          FarolML — inteligência de preço para quem vende no Mercado
          Livre.
        </p>
      </footer>
    </div>
  );
}
