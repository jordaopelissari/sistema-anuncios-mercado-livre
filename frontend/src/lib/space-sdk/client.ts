// ─────────────────────────────────────────────────────────────────────────────
// Cliente REST do front (etapa 32 — sem mock, sem POST /actions).
//
// Como funciona a conversa com o backend:
//
//   • A base URL da API é resolvida em tempo de execução (sem rebuild):
//       1. a substituição salva na tela Integração (localStorage
//          "mpia-api-base-url") — é o "mudar a base URL nas configurações";
//       2. o arquivo public/config.json (servido junto com o front);
//       3. a variável de build VITE_API_BASE_URL (padrão inicial);
//       4. http://localhost:5080.
//   • Toda chamada é REST (GET/POST/PUT/PATCH/DELETE) para a rota do
//     recurso (/api/ads, /api/companies, …). Os corpos JSON vão em
//     snake_case (a API serializa tudo assim); os argumentos das
//     chamadas continuam em camelCase no código e são convertidos aqui.
//   • Toda chamada leva `Authorization: Bearer <token do Keycloak>` —
//     o token que o login (página do Keycloak) devolveu, lido da sessão
//     salva no navegador. Em 401 o cliente tenta renovar o token com o
//     refresh_token (uma vez) e repete a chamada.
//   • O token antiforgery é pedido em GET {base}/antiforgery/token na
//     primeira escrita, guardado SÓ em memória (nunca em disco/
//     localStorage — um XSS não acha token salvo para roubar) e enviado
//     no header X-XSRF-TOKEN, com credentials:include para o cookie
//     revalidador viajar junto. É um token REAL do ASP.NET Core — nada
//     de token fixo ou desligado.
// ─────────────────────────────────────────────────────────────────────────────

import { MutationCache, QueryClient } from "@tanstack/react-query";

// ── Configuração em tempo de execução ────────────────────────────────────────

export interface RuntimeConfig {
  apiBaseUrl: string;
  keycloakUrl: string;
  keycloakRealm: string;
  keycloakClientId: string;
  sentryDsn?: string;
  // Site key PÚBLICA do Cloudflare Turnstile (captcha do cadastro).
  // Vazia/ausente = sem widget (dev). A secret key fica só no
  // backend, por variável de ambiente — nunca aqui.
  turnstileSiteKey?: string;
}

const DEFAULT_API_BASE_URL = "http://localhost:5080";
const DEFAULT_KEYCLOAK_URL = "http://localhost:8080";

/** Chave da substituição da base URL (tela Integração). */
export const API_BASE_URL_OVERRIDE_KEY = "mpia-api-base-url";

let runtimeConfigPromise: Promise<RuntimeConfig> | null = null;

export function getRuntimeConfig(): Promise<RuntimeConfig> {
  if (!runtimeConfigPromise) {
    runtimeConfigPromise = (async () => {
      const envApi = import.meta.env["VITE_API_BASE_URL"] as string | undefined;
      const envKc = import.meta.env["VITE_KEYCLOAK_URL"] as string | undefined;
      const envTurnstile = import.meta.env["VITE_TURNSTILE_SITE_KEY"] as
        | string
        | undefined;
      let file: Partial<RuntimeConfig> = {};
      try {
        const res = await fetch("/config.json", { cache: "no-store" });
        if (res.ok) file = (await res.json()) as Partial<RuntimeConfig>;
      } catch {
        // sem config.json: valem as variáveis de build / padrões
      }
      return {
        apiBaseUrl: (file.apiBaseUrl ?? envApi ?? DEFAULT_API_BASE_URL).replace(
          /\/+$/,
          "",
        ),
        keycloakUrl: (file.keycloakUrl ?? envKc ?? DEFAULT_KEYCLOAK_URL).replace(
          /\/+$/,
          "",
        ),
        keycloakRealm: file.keycloakRealm ?? "MP-IA",
        keycloakClientId: file.keycloakClientId ?? "mpia-front",
        sentryDsn: file.sentryDsn,
        turnstileSiteKey: file.turnstileSiteKey ?? envTurnstile,
      };
    })();
  }
  return runtimeConfigPromise;
}

/** A base URL efetiva da API (com a substituição da tela Integração). */
export async function getApiBaseUrl(): Promise<string> {
  try {
    const override = window.localStorage.getItem(API_BASE_URL_OVERRIDE_KEY);
    if (override && override.trim()) return override.trim().replace(/\/+$/, "");
  } catch {
    // storage indisponível: segue para o config.json
  }
  return (await getRuntimeConfig()).apiBaseUrl;
}

/** Salva (ou limpa, com null) a substituição da base URL. Quem chama
 *  recarrega a página para as chamadas passarem a usar a nova base. */
export function setApiBaseUrlOverride(url: string | null): void {
  try {
    if (url && url.trim()) {
      window.localStorage.setItem(API_BASE_URL_OVERRIDE_KEY, url.trim());
    } else {
      window.localStorage.removeItem(API_BASE_URL_OVERRIDE_KEY);
    }
  } catch {
    // storage indisponível — a substituição não persiste
  }
}

// ── Sessão ───────────────────────────────────────────────────────────────────

// A chave da sessão no navegador — a fonte única dela é aqui, porque é
// o cliente quem lê o token para montar o Bearer. O App a importa daqui
// (via lib/app-helpers.ts) para salvar/ler a mesma sessão.
export const SESSION_KEY = "uniao-app-session-v2";

export interface StoredSession {
  username: string;
  role: "admin" | "comum";
  storeId: string | null;
  token: string | null;
  refreshToken?: string | null;
  expiresAt?: number | null;
  // The Keycloak id_token, kept so logout can end the SSO session
  // directly (id_token_hint) instead of showing Keycloak's confirm page.
  idToken?: string | null;
}

export function readStoredSession(): StoredSession | null {
  try {
    const raw = window.localStorage.getItem(SESSION_KEY);
    if (!raw) return null;
    const parsed = JSON.parse(raw) as Partial<StoredSession>;
    // A sessão provisória do callback do Keycloak tem username: "" e um
    // token válido — o /me é justamente a chamada que descobre o
    // username. Rejeitar a sessão por username vazio fazia o Bearer
    // nunca ser enviado (e a API caía no esquema Dev, 401 em tudo).
    // Só é sessão inválida se não houver nada salvo / JSON inválido.
    return {
      username: typeof parsed.username === "string" ? parsed.username : "",
      role: parsed.role === "admin" ? "admin" : "comum",
      storeId: typeof parsed.storeId === "string" ? parsed.storeId : null,
      token: typeof parsed.token === "string" ? parsed.token : null,
      refreshToken:
        typeof parsed.refreshToken === "string" ? parsed.refreshToken : null,
      expiresAt: typeof parsed.expiresAt === "number" ? parsed.expiresAt : null,
      idToken: typeof parsed.idToken === "string" ? parsed.idToken : null,
    };
  } catch {
    return null;
  }
}

function sessionToken(): string | null {
  return readStoredSession()?.token ?? null;
}

/** Renova o access token com o refresh_token do Keycloak (uma vez). */
export async function refreshSessionToken(): Promise<boolean> {
  const session = readStoredSession();
  if (!session?.refreshToken) return false;
  try {
    const cfg = await getRuntimeConfig();
    const body = new URLSearchParams({
      grant_type: "refresh_token",
      client_id: cfg.keycloakClientId,
      refresh_token: session.refreshToken,
    });
    const res = await fetch(
      `${cfg.keycloakUrl}/realms/${cfg.keycloakRealm}/protocol/openid-connect/token`,
      {
        method: "POST",
        headers: { "content-type": "application/x-www-form-urlencoded" },
        body,
      },
    );
    if (!res.ok) return false;
    const data = (await res.json()) as {
      access_token?: string;
      refresh_token?: string;
      expires_in?: number;
      id_token?: string;
    };
    if (!data.access_token) return false;
    window.localStorage.setItem(
      SESSION_KEY,
      JSON.stringify({
        ...session,
        token: data.access_token,
        refreshToken: data.refresh_token ?? session.refreshToken,
        expiresAt: data.expires_in
          ? Date.now() + data.expires_in * 1000
          : session.expiresAt ?? null,
        idToken: data.id_token ?? session.idToken ?? null,
      }),
    );
    // Access token novo: o antiforgery em cache pode ter nascido com o
    // Bearer antigo — a próxima escrita busca um token novo.
    resetAntiforgeryToken();
    return true;
  } catch {
    return false;
  }
}

// ── Antiforgery: pedido uma vez, guardado só em memória ─────────────────────

let antiforgeryToken: Promise<string | null> | null = null;

/**
 * Descarta o token antiforgery em cache. O ASP.NET Core amarra o request
 * token ao usuário que o gerou (o claim de nome no momento do
 * GetAndStoreTokens): um token gerado anônimo e usado com Bearer de outro
 * usuário falha na validação ("meant for a different claims-based user")
 * e o middleware UseAntiforgery devolve 400 ProblemDetails em TODA
 * escrita. Por isso o cache é zerado sempre que a sessão muda (login,
 * logout, refresh) — a próxima escrita busca um token novo, já com o
 * Bearer do usuário atual.
 */
export function resetAntiforgeryToken(): void {
  antiforgeryToken = null;
}

export function fetchAntiforgeryToken(): Promise<string | null> {
  if (!antiforgeryToken) {
    antiforgeryToken = (async () => {
      try {
        const base = await getApiBaseUrl();
        const headers: Record<string, string> = {};
        // O token antiforgery é amarrado ao usuário autenticado que o
        // gerou — sem o Bearer aqui ele nasce anônimo e o PATCH/POST
        // seguinte, enviado com o Bearer do usuário, dá 400 sempre.
        const bearer = sessionToken();
        if (bearer) headers["authorization"] = `Bearer ${bearer}`;
        const res = await fetch(`${base}/api/v1/antiforgery/token`, {
          credentials: "include",
          headers,
        });
        if (!res.ok) return null;
        const body = (await res.json()) as { token?: unknown };
        return typeof body.token === "string" ? body.token : null;
      } catch {
        return null;
      }
    })();
  }
  return antiforgeryToken;
}

// ── O cliente REST ───────────────────────────────────────────────────────────

export class ActionCallError extends Error {
  readonly status: number;
  constructor(message: string, status: number) {
    super(message);
    this.status = status;
  }
}

/** camelCase → snake_case, recursivo (só para os corpos JSON enviados). */
export function toSnakeCaseKeys(value: unknown): unknown {
  if (Array.isArray(value)) return value.map(toSnakeCaseKeys);
  if (value !== null && typeof value === "object") {
    const out: Record<string, unknown> = {};
    for (const [k, v] of Object.entries(value as Record<string, unknown>)) {
      const snake = k.replace(/[A-Z]/g, (c) => `_${c.toLowerCase()}`);
      out[snake] = toSnakeCaseKeys(v);
    }
    return out;
  }
  return value;
}

export type HttpMethod = "GET" | "POST" | "PUT" | "PATCH" | "DELETE";

// ── Sessão expirada (401 definitivo) ─────────────────────────────────────────
// Quando uma chamada autenticada recebe 401 e o refresh também falha, a
// sessão acabou: o App registra aqui o que fazer (limpar a sessão e
// voltar para a home pública, uma única vez). Sem isso, cada query em
// cache tentava de novo e o console enchia de 401 repetido.
type UnauthorizedHandler = () => void;
let unauthorizedHandler: UnauthorizedHandler | null = null;

export function setUnauthorizedHandler(
  handler: UnauthorizedHandler | null,
): void {
  unauthorizedHandler = handler;
}

export async function rest<T>(
  method: HttpMethod,
  path: string,
  opts: {
    query?: Record<string, string | number | boolean | undefined | null>;
    body?: unknown;
    /** Rota pública (cadastro): sai sem Bearer, antiforgery anônimo. */
    public?: boolean;
  } = {},
): Promise<T> {
  const base = await getApiBaseUrl();
  const query = new URLSearchParams();
  for (const [k, v] of Object.entries(opts.query ?? {})) {
    if (v !== undefined && v !== null && v !== "") query.set(k, String(v));
  }
  const url = `${base}${path}${query.size ? `?${query.toString()}` : ""}`;
  const headers: Record<string, string> = {};
  const bearer = sessionToken();
  // Toda rota /api/* exige Bearer. Sem token (home pública, pós-logout)
  // a chamada nem sai do navegador: era isso que gerava 401 repetido no
  // console/network deslogado. Quem chama trata como sessão ausente.
  if (path.startsWith("/api/v1/") && !bearer && !opts.public) {
    throw new ActionCallError(
      "Sessão não iniciada: faça login para continuar.",
      401,
    );
  }
  if (bearer) headers["authorization"] = `Bearer ${bearer}`;
  const isWrite = method !== "GET";
  if (isWrite) {
    headers["content-type"] = "application/json";
    const xsrf = await fetchAntiforgeryToken();
    if (xsrf) headers["x-xsrf-token"] = xsrf;
  }

  const doFetch = () =>
    fetch(url, {
      method,
      headers,
      credentials: "include",
      body: isWrite
        ? JSON.stringify(toSnakeCaseKeys(opts.body ?? {}))
        : undefined,
    });

  let res = await doFetch();
  // 401: o access token expirou — renova uma vez e repete a chamada.
  // O antiforgery em cache nasceu com o Bearer antigo (o refresh já
  // zerou o cache): busca um token novo antes de repetir, senão a
  // repetição morre em 400 de antiforgery.
  if (res.status === 401 && bearer && (await refreshSessionToken())) {
    const fresh = sessionToken();
    if (fresh) headers["authorization"] = `Bearer ${fresh}`;
    if (isWrite) {
      const xsrf = await fetchAntiforgeryToken();
      if (xsrf) headers["x-xsrf-token"] = xsrf;
    }
    res = await doFetch();
  }
  let body: unknown = await res.clone().json().catch(() => null);
  // 400 de antiforgery: o token em cache ficou velho — deploy novo
  // trocou as chaves que assinam o token, ou a sessão mudou sem passar
  // pelos resets. Descarta, busca um token novo (o cookie é refeito
  // junto) e repete a escrita uma única vez.
  const antiforgeryFailed =
    res.status === 400 &&
    body !== null &&
    typeof body === "object" &&
    (body as { code?: unknown }).code === "antiforgery_failed";
  if (isWrite && antiforgeryFailed) {
    resetAntiforgeryToken();
    const xsrf = await fetchAntiforgeryToken();
    if (xsrf) headers["x-xsrf-token"] = xsrf;
    res = await doFetch();
    body = await res.clone().json().catch(() => null);
  }
  if (res.status === 401 && bearer) {
    // 401 mesmo após tentar o refresh: sessão expirada de verdade.
    // Avisa o App uma vez para limpar a sessão e voltar à home —
    // sem isso as queries em cache ficavam repetindo a chamada.
    unauthorizedHandler?.();
  }
  if (!res.ok) {
    const message =
      body && typeof body === "object" && "error" in body
        ? String((body as { error: unknown }).error)
        : `A chamada ${method} ${path} falhou (HTTP ${res.status}).`;
    throw new ActionCallError(message, res.status);
  }
  return body as T;
}

// ── Aviso de falha (mutations sem tratamento próprio nunca são silenciosas) ─

type FailureNoticeText = () => string;
let failureNoticeText: FailureNoticeText = () =>
  "Algo deu errado ao salvar. Tente de novo.";

export function setFailureNoticeText(fn: FailureNoticeText): void {
  failureNoticeText = fn;
}

function showFailureNotice(): void {
  const id = "action-failure-notice";
  let el = document.getElementById(id);
  if (!el) {
    el = document.createElement("div");
    el.id = id;
    el.setAttribute("role", "alert");
    el.style.cssText =
      "position:fixed;left:50%;bottom:24px;transform:translateX(-50%);z-index:9999;" +
      "background:#1a1a1e;color:#f5f4f0;padding:10px 16px;border-radius:10px;" +
      "font:600 14px system-ui,sans-serif;box-shadow:0 8px 24px rgba(0,0,0,.35)";
    document.body.appendChild(el);
  }
  el.textContent = failureNoticeText();
  el.style.display = "block";
  window.setTimeout(() => {
    if (el) el.style.display = "none";
  }, 4000);
}

// ── QueryClient compartilhado ────────────────────────────────────────────────

export const spaceQueryClient = new QueryClient({
  defaultOptions: {
    queries: {
      // 401/403 não se resolve tentando de novo — o retry padrão (3x)
      // só multiplicava o mesmo erro no console. Falha transitória
      // (rede, 5xx) mantém as tentativas de sempre.
      retry: (failureCount, error) => {
        if (
          error instanceof ActionCallError &&
          (error.status === 401 || error.status === 403)
        ) {
          return false;
        }
        return failureCount < 3;
      },
    },
    mutations: {
      retry: false,
    },
  },
  mutationCache: new MutationCache({
    onError: (error, _vars, _ctx, mutation) => {
      // Só avisa quando a mutation não tratou o erro por conta própria.
      if (!mutation.options.onError && !mutation.options.onSettled) {
        console.error(error);
        showFailureNotice();
      }
    },
  }),
});

// ── Arquivos → base64 (o logo do banner sobe assim para o backend validar) ──

/** Lê um File/Blob para o formato que a API espera: base64 + mime. */
export async function fileToBase64(
  file: Blob,
): Promise<{ dataBase64: string; mimeType: string }> {
  const buffer = await file.arrayBuffer();
  return {
    dataBase64: bytesToBase64(new Uint8Array(buffer)),
    mimeType: file.type,
  };
}

export function bytesToBase64(bytes: Uint8Array): string {
  let binary = "";
  const CHUNK = 0x8000;
  for (let i = 0; i < bytes.length; i += CHUNK) {
    binary += String.fromCharCode(...bytes.subarray(i, i + CHUNK));
  }
  return btoa(binary);
}
