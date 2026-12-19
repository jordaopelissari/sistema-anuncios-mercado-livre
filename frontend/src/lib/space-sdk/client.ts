import { MutationCache, QueryClient } from "@tanstack/react-query";

export interface RuntimeConfig {
  apiBaseUrl: string;
  keycloakUrl: string;
  keycloakRealm: string;
  keycloakClientId: string;
  sentryDsn?: string;

  turnstileSiteKey?: string;
}

const DEFAULT_API_BASE_URL = "http://localhost:5080";
const DEFAULT_KEYCLOAK_URL = "http://localhost:8080";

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

export async function getApiBaseUrl(): Promise<string> {
  try {
    const override = window.localStorage.getItem(API_BASE_URL_OVERRIDE_KEY);
    if (override && override.trim()) return override.trim().replace(/\/+$/, "");
  } catch {

  }
  return (await getRuntimeConfig()).apiBaseUrl;
}

export function setApiBaseUrlOverride(url: string | null): void {
  try {
    if (url && url.trim()) {
      window.localStorage.setItem(API_BASE_URL_OVERRIDE_KEY, url.trim());
    } else {
      window.localStorage.removeItem(API_BASE_URL_OVERRIDE_KEY);
    }
  } catch {

  }
}

const LEGACY_SESSION_KEY = "uniao-app-session-v2";

export function clearLegacySession(): void {
  try {
    window.localStorage.removeItem(LEGACY_SESSION_KEY);
    window.sessionStorage.removeItem("mpia-kc-state");
    window.sessionStorage.removeItem("mpia-kc-verifier");
  } catch {

  }
}

let antiforgeryToken: Promise<string | null> | null = null;

export function resetAntiforgeryToken(): void {
  antiforgeryToken = null;
}

export function fetchAntiforgeryToken(): Promise<string | null> {
  if (!antiforgeryToken) {
    antiforgeryToken = (async () => {
      try {
        const base = await getApiBaseUrl();
        const res = await fetch(`${base}/api/v1/antiforgery/token`, {
          credentials: "include",
        });
        if (!res.ok) return null;
        const body = (await res.json()) as {
          data?: { token?: unknown };
          token?: unknown;
        };
        const token = body.data?.token ?? body.token;
        return typeof token === "string" ? token : null;
      } catch {
        return null;
      }
    })();
  }
  return antiforgeryToken;
}

export class ActionCallError extends Error {
  readonly status: number;
  readonly code: string;
  readonly correlationId: string;
  constructor(
    message: string,
    status: number,
    code = "",
    correlationId = "",
  ) {
    super(message);
    this.status = status;
    this.code = code;
    this.correlationId = correlationId;
  }
}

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
  let body: unknown = await res.clone().json().catch(() => null);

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
  if (res.status === 401 && !opts.public) {
    unauthorizedHandler?.();
  }
  const stepUpRequired =
    res.status === 403 &&
    body !== null &&
    typeof body === "object" &&
    (body as { code?: unknown }).code === "step_up_required";
  if (stepUpRequired) {
    const returnUrl = encodeURIComponent(window.location.href);
    window.location.assign(
      `${base}/api/v1/auth/step-up?return_url=${returnUrl}`,
    );
  }
  const envelope =
    body && typeof body === "object" && "success" in body
      ? (body as {
          success: unknown;
          data?: unknown;
          error?: { code?: unknown; message?: unknown } | null;
          correlationId?: unknown;
        })
      : null;
  if (!res.ok || envelope?.success === false) {
    const correlationId =
      typeof envelope?.correlationId === "string"
        ? envelope.correlationId
        : "";
    const baseMessage =
      typeof envelope?.error?.message === "string" &&
      envelope.error.message
        ? envelope.error.message
        : "Algo deu errado. Tente de novo.";
    throw new ActionCallError(
      correlationId
        ? `${baseMessage} Se o problema continuar, entre em ` +
          `contato informando o código ${correlationId}.`
        : baseMessage,
      res.status,
      typeof envelope?.error?.code === "string"
        ? envelope.error.code
        : "",
      correlationId,
    );
  }
  return (envelope ? envelope.data : body) as T;
}

type FailureNoticeText = () => string;
let failureNoticeText: FailureNoticeText = () =>
  "Algo deu errado ao salvar. Tente de novo.";

export function setFailureNoticeText(fn: FailureNoticeText): void {
  failureNoticeText = fn;
}

function showFailureNotice(error?: unknown): void {
  const id = "action-failure-notice";
  let el = document.getElementById(id);
  if (!el) {
    el = document.createElement("div");
    el.id = id;
    el.setAttribute("role", "alert");
    el.style.cssText =
      "position:fixed;left:50%;bottom:24px;transform:translateX(-50%);z-index:9999;" +
      "background:#1a1a1e;color:#f5f4f0;padding:12px 16px;border-radius:10px;" +
      "font:600 14px system-ui,sans-serif;box-shadow:0 8px 24px rgba(0,0,0,.35);" +
      "max-width:min(92vw,560px);text-align:center";
    document.body.appendChild(el);
  }
  const correlationId =
    error instanceof ActionCallError ? error.correlationId : "";
  el.replaceChildren();
  const text = document.createElement("div");
  text.style.cssText = "user-select:all;word-break:break-all";
  text.textContent = correlationId
    ? `${failureNoticeText()} Se o problema continuar, entre em ` +
      `contato informando o código ${correlationId}.`
    : failureNoticeText();
  el.appendChild(text);
  if (correlationId) {
    const copy = document.createElement("button");
    copy.type = "button";
    copy.textContent = "Copiar código";
    copy.style.cssText =
      "margin-top:10px;background:#ffcc00;color:#1a1a1e;border:0;" +
      "border-radius:8px;padding:8px 14px;font:700 13px system-ui,sans-serif;" +
      "cursor:pointer";
    copy.onclick = () => {
      void navigator.clipboard
        ?.writeText(correlationId)
        .then(() => {
          copy.textContent = "Código copiado";
        })
        .catch(() => {
          copy.textContent = "Selecione e copie o código acima";
        });
    };
    el.appendChild(copy);
  }
  el.style.display = "block";
  window.setTimeout(() => {
    if (el) el.style.display = "none";
  }, 12000);
}

export const spaceQueryClient = new QueryClient({
  defaultOptions: {
    queries: {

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

      if (!mutation.options.onError && !mutation.options.onSettled) {
        console.error(error);
        showFailureNotice(error);
      }
    },
  }),
});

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
