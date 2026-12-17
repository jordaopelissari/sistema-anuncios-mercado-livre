// Integração e ambiente (etapa 32 — sem mock).
//
// O front fala SÓ com o backend real (API C# + Postgres + Keycloak).
// Não existe mais chave isMockEnabled, nem documento JSON de mock para
// exportar/importar: os dados de exemplo vivem no banco, inseridos pelo
// seed quando o compose sobe.
//
// O que esta tela faz:
//
//   • Mostra a base URL efetiva da API e deixa TROCAR a base URL: a
//     troca é salva no navegador (localStorage "mpia-api-base-url") e
//     vale na hora — sem rebuild, sem mexer no código. A base padrão
//     vem de public/config.json (ou de VITE_API_BASE_URL na build).
//   • Testa a conexão com o backend (GET /api/system/status): banco,
//     Keycloak, Redis e seed, passo a passo.
//   • Explica como o front conversa com o backend: Bearer do Keycloak
//     + antiforgery real (X-XSRF-TOKEN, pedido na abertura e guardado
//     só em memória — um XSS não acha token salvo para roubar).

import { useState } from "react";
import { useMutation, useQuery } from "@tanstack/react-query";
import {
  ArrowLeft,
  Check,
  Loader2,
  LogOut,
  RotateCcw,
  Server,
  ShieldCheck,
} from "lucide-react";
import { api } from "../../api/client";
import {
  API_BASE_URL_OVERRIDE_KEY,
  getApiBaseUrl,
  setApiBaseUrlOverride,
} from "../../lib/space-sdk/client";
import type { HandshakeStep } from "../../api/types";
import { RateLimitSettings } from "./RateLimitSettings";

export function endpointHost(endpoint: string | null): string | null {
  if (!endpoint) return null;
  try {
    return new URL(endpoint).host;
  } catch {
    return endpoint;
  }
}

// Cache de sessão para os assets que o BACKEND envia: o front nunca
// envia arquivos — o backend serve as imagens (o logo do banner é o
// exemplo) e o front carrega cada uma UMA vez por sessão e a mantém no
// cache do navegador, em vez de buscar de novo a cada tela. Preload é o
// que enche esse cache; as tags <img> depois renderizam a partir dele.
const sessionPreloadedAssets = new Set<string>();

export function preloadSessionImage(url: string | null | undefined): void {
  if (!url || sessionPreloadedAssets.has(url)) return;
  sessionPreloadedAssets.add(url);
  const img = new Image();
  img.src = url;
}

// Selo pequeno da área logada: o usuário sempre vê a base URL do
// backend real que está usando.
export function IntegrationBadge(props: { apiBaseUrl: string | null }) {
  return (
    <span className="inline-flex items-center gap-1.5 rounded-full bg-emerald-400/20 px-2.5 py-1 text-xs font-bold text-emerald-200">
      <Server size={13} aria-hidden />
      Backend real · {endpointHost(props.apiBaseUrl) ?? "sem base URL"}
    </span>
  );
}

const STEP_STATUS_STYLE: Record<
  HandshakeStep["status"],
  { label: string; className: string }
> = {
  ok: {
    label: "OK",
    className:
      "bg-emerald-100 text-emerald-800 dark:bg-emerald-950 dark:text-emerald-200",
  },
  mock: {
    label: "Mock",
    className:
      "bg-amber-100 text-amber-900 dark:bg-amber-950 dark:text-amber-200",
  },
  falhou: {
    label: "Falhou",
    className:
      "bg-red-100 text-red-800 dark:bg-red-950 dark:text-red-200",
  },
  pulado: {
    label: "Pulado",
    className:
      "bg-zinc-200 text-zinc-700 dark:bg-zinc-800 dark:text-zinc-300",
  },
};

function HandshakeSteps(props: { steps: HandshakeStep[] }) {
  return (
    <ol className="mt-3 flex flex-col gap-2">
      {props.steps.map((step) => (
        <li
          key={step.key}
          className="flex items-start gap-2.5 rounded-lg border border-[var(--border)] px-3 py-2.5"
        >
          <span
            className={`mt-0.5 inline-flex shrink-0 items-center rounded-full px-2 py-0.5 text-[11px] font-bold ${
              STEP_STATUS_STYLE[step.status]?.className ??
              STEP_STATUS_STYLE.pulado.className
            }`}
          >
            {STEP_STATUS_STYLE[step.status]?.label ?? step.status}
          </span>
          <span className="min-w-0">
            <span className="block text-sm font-bold">{step.label}</span>
            <span className="block text-xs leading-relaxed text-[var(--dim)]">
              {step.detail}
            </span>
          </span>
        </li>
      ))}
    </ol>
  );
}

export function AdminIntegrationPage(props: {
  onBack: () => void;
  onLogout: () => void;
}) {
  const integrationQuery = useQuery({
    queryKey: ["integration"],
    queryFn: () => api.getIntegration(),
  });
  const integration = integrationQuery.data ?? null;

  const [baseUrlInput, setBaseUrlInput] = useState<string | null>(null);
  const [baseUrlSaved, setBaseUrlSaved] = useState(false);
  const [baseUrlError, setBaseUrlError] = useState<string | null>(null);

  const statusMutation = useMutation({
    mutationFn: () => api.getSystemStatus(),
  });

  // A base URL efetiva agora (a substituição salva, ou a do config.json).
  const effectiveBaseUrlQuery = useQuery({
    queryKey: ["api-base-url"],
    queryFn: () => getApiBaseUrl(),
  });
  const effectiveBaseUrl = effectiveBaseUrlQuery.data ?? null;
  const currentInput =
    baseUrlInput ?? effectiveBaseUrl ?? integration?.api_base_url ?? "";

  function saveBaseUrl() {
    const value = currentInput.trim();
    if (!value) {
      setBaseUrlError("Digite a base URL da API (ex.: http://localhost:5080).");
      return;
    }
    let parsed: URL;
    try {
      parsed = new URL(value);
    } catch {
      setBaseUrlError("Base URL inválida — use http://host:porta.");
      return;
    }
    if (parsed.protocol !== "http:" && parsed.protocol !== "https:") {
      setBaseUrlError("Base URL inválida — use http:// ou https://.");
      return;
    }
    setBaseUrlError(null);
    setApiBaseUrlOverride(parsed.origin);
    setBaseUrlSaved(true);
    window.setTimeout(() => window.location.reload(), 600);
  }

  function resetBaseUrl() {
    setApiBaseUrlOverride(null);
    try {
      window.localStorage.removeItem(API_BASE_URL_OVERRIDE_KEY);
    } catch {
      // ignore
    }
    setBaseUrlSaved(true);
    window.setTimeout(() => window.location.reload(), 600);
  }

  const inputClass =
    "w-full rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 py-2.5 font-mono text-sm";

  return (
    <>
      <div className="bg-[var(--header-bg)] text-[var(--header-text)]">
        <div className="mx-auto w-full max-w-5xl px-4 pt-safe pb-5">
          <div className="mt-4 flex items-center gap-3">
            <button
              type="button"
              onClick={props.onBack}
              aria-label="Voltar"
              className="flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--header-border)] px-3 py-2 text-sm font-bold"
            >
              <ArrowLeft size={16} aria-hidden />
              Voltar
            </button>
            <div className="min-w-0 flex-1">
              <h1 className="truncate text-lg leading-tight font-extrabold">
                Integração e ambiente
              </h1>
              <p className="truncate text-xs opacity-70">
                Backend real — sem dados simulados.
              </p>
            </div>
            <button
              type="button"
              onClick={props.onLogout}
              aria-label="Sair da área do admin"
              className="flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--header-border)] px-3 py-2 text-sm font-bold"
            >
              <LogOut size={16} aria-hidden />
              Sair
            </button>
          </div>
        </div>
      </div>

      <main className="mx-auto w-full max-w-5xl px-4 pt-6 pb-10">
        <div className="flex flex-col gap-5">
          {/* Base URL da API */}
          <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-5">
            <h2 className="text-base font-extrabold">Base URL da API</h2>
            <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
              É aqui que o front aponta. Por padrão é{" "}
              <code className="font-mono font-bold text-[var(--text)]">
                http://localhost:5080
              </code>{" "}
              (do{" "}
              <code className="font-mono font-bold text-[var(--text)]">
                public/config.json
              </code>
              ). Para apontar para outra API — outro computador, outro
              ambiente — basta trocar aqui: a mudança vale na hora, sem
              rebuild e sem mexer no código.
            </p>

            <div className="mt-4">
              <label
                htmlFor="api-base-url"
                className="block text-xs font-bold tracking-wide uppercase text-[var(--dim)]"
              >
                Base URL atual
              </label>
              <input
                id="api-base-url"
                value={currentInput}
                onChange={(e) => {
                  setBaseUrlInput(e.target.value);
                  setBaseUrlSaved(false);
                }}
                placeholder="http://localhost:5080"
                autoCapitalize="none"
                spellCheck={false}
                className={`${inputClass} mt-1`}
              />
              <p className="mt-1.5 text-xs text-[var(--dim)]">
                Em uso agora:{" "}
                <code className="font-mono font-bold text-[var(--text)]">
                  {effectiveBaseUrl ?? "carregando…"}
                </code>
                {integration?.keycloak_url ? (
                  <>
                    {" "}
                    · Keycloak:{" "}
                    <code className="font-mono font-bold text-[var(--text)]">
                      {integration.keycloak_url}
                    </code>
                  </>
                ) : null}
                {integration ? (
                  <>
                    {" "}
                    · Redis:{" "}
                    <code className="font-mono font-bold text-[var(--text)]">
                      {integration.redis_enabled ? "ativo" : "desligado"}
                    </code>
                  </>
                ) : null}
              </p>
              {baseUrlError ? (
                <p className="mt-2 text-sm text-red-600" role="alert">
                  {baseUrlError}
                </p>
              ) : null}
              {baseUrlSaved ? (
                <p className="mt-2 flex items-center gap-1.5 text-sm font-semibold text-emerald-600 dark:text-emerald-400">
                  <Check size={15} aria-hidden /> Salvo. Recarregando…
                </p>
              ) : null}
              <div className="mt-3 flex flex-wrap gap-2">
                <button
                  type="button"
                  onClick={saveBaseUrl}
                  className="rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 text-sm font-bold text-[var(--accent-ink)]"
                >
                  Salvar base URL
                </button>
                <button
                  type="button"
                  onClick={resetBaseUrl}
                  className="flex items-center gap-1.5 rounded-[var(--radius)] border border-[var(--border)] px-4 py-2.5 text-sm font-bold"
                >
                  <RotateCcw size={15} aria-hidden />
                  Voltar ao padrão (localhost)
                </button>
              </div>
            </div>
          </section>

          {/* Limites de consultas ao Mercado Livre (admin) */}
          <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-5">
            <h2 className="text-base font-extrabold">
              Limites de consultas ao Mercado Livre
            </h2>
            <div className="mt-3">
              <RateLimitSettings mode="padrao" />
            </div>
          </section>

          {/* Status do sistema */}
          <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-5">
            <h2 className="text-base font-extrabold">Status do sistema</h2>
            <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
              Testa a conexão com o backend: banco de dados, Keycloak, Redis
              e os dados de exemplo (seed).
            </p>
            <button
              type="button"
              onClick={() => statusMutation.mutate()}
              disabled={statusMutation.isPending}
              className="mt-3 flex items-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
            >
              {statusMutation.isPending ? (
                <Loader2 size={16} aria-hidden className="animate-spin" />
              ) : (
                <Server size={16} aria-hidden />
              )}
              {statusMutation.isPending ? "Testando…" : "Testar conexão"}
            </button>
            {statusMutation.data ? (
              <HandshakeSteps steps={statusMutation.data.steps} />
            ) : null}
            {statusMutation.isError ? (
              <p className="mt-2 text-sm text-red-600">
                Não foi possível rodar o teste agora. Tente de novo.
              </p>
            ) : null}
          </section>

          {/* Como funciona */}
          <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-5">
            <h2 className="flex items-center gap-2 text-base font-extrabold">
              <ShieldCheck size={17} aria-hidden />
              Como o front conversa com o backend
            </h2>
            <ul className="mt-2 flex list-disc flex-col gap-1.5 pl-5 text-sm leading-relaxed text-[var(--dim)]">
              <li>
                Cada tela chama a sua rota REST (
                <code className="font-mono text-[var(--text)]">
                  /api/ads
                </code>
                ,{" "}
                <code className="font-mono text-[var(--text)]">/api/companies</code>
                ,{" "}
                <code className="font-mono text-[var(--text)]">
                  /api/settings
                </code>
                , …) — não existe mais uma única chamada para tudo.
              </li>
              <li>
                Cada requisição leva{" "}
                <code className="font-mono text-[var(--text)]">
                  Authorization: Bearer &lt;token do Keycloak&gt;
                </code>{" "}
                e o token antiforgery (
                <code className="font-mono text-[var(--text)]">
                  X-XSRF-TOKEN
                </code>
                ), pedido na abertura da sessão e guardado só em memória.
              </li>
              <li>
                O login é a página do Keycloak (realm MP-IA). Quem esqueceu
                a senha recebe o e-mail de recuperação do Keycloak.
              </li>
              <li>
                Os dados de exemplo (340 anúncios, 3 lojas, usuários e
                liberações) são o seed do banco — entram quando o compose
                sobe e ficam lá, sem depender do navegador.
              </li>
            </ul>
          </section>
        </div>
      </main>
    </>
  );
}
