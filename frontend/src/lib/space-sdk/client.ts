// ─────────────────────────────────────────────────────────────────────────────
// Substituto local do `@hatch/space-sdk/client` (o cliente RPC tipado).
//
// Como funciona a conversa com o backend, nos dois modos:
//
//   • A base URL vem de `VITE_API_BASE_URL` (ver .env.example). Com o mock
//     ligado (isMockEnabled), ela aponta para o endpoint fictício do mock
//     — http://localhost:5057, o servidor em server/ deste pacote. Com o
//     mock desligado, aponta para o backend real. Trocar de modo é só
//     trocar a base URL: o protocolo é o mesmo.
//   • Toda chamada é um POST {base}/actions com { action, args }.
//   • Toda chamada leva `Authorization: Bearer <token da sessão>` — o
//     token que o login devolveu, lido da sessão salva no navegador.
//   • O token antiforgery é pedido em GET {base}/antiforgery/token na
//     primeira chamada, guardado SÓ em memória (nunca em disco/localStorage
//     — um XSS não acha token salvo para roubar) e enviado no header
//     X-XSRF-TOKEN. Se o backend tiver o antiforgery desabilitado (404),
//     a conversa segue só com o Bearer. Token fixo também é aceito.
// ─────────────────────────────────────────────────────────────────────────────

import { MutationCache, QueryClient } from "@tanstack/react-query";
import type { input as ZodInput, ZodType } from "zod";

// ── Tipos (os mesmos que o cliente original expõe) ───────────────────────────

export type ApiRequest<
  C extends Record<string, (args: never) => Promise<unknown>>,
  K extends keyof C,
> = Parameters<C[K]>[0];

export type ApiResponse<
  C extends Record<string, (args: never) => Promise<unknown>>,
  K extends keyof C,
> = Awaited<ReturnType<C[K]>>;

type ClientActionShape = { request: ZodType; response: ZodType };

export type ActionClient<A extends Record<string, ClientActionShape>> = {
  [K in keyof A]: (
    args: ZodInput<A[K]["request"]>,
  ) => Promise<import("zod").output<A[K]["response"]>>;
};

// ── Configuração ─────────────────────────────────────────────────────────────

const API_BASE_URL = (
  import.meta.env["VITE_API_BASE_URL"] ?? "http://localhost:5057"
).replace(/\/+$/, "");

// A chave da sessão no navegador — a fonte única dela é aqui, porque é
// o cliente quem lê o token para montar o Bearer. O App a importa daqui
// (via lib/app-helpers.ts) para salvar/ler a mesma sessão.
export const SESSION_KEY = "uniao-app-session-v2";

function sessionToken(): string | null {
  try {
    const raw = window.localStorage.getItem(SESSION_KEY);
    if (!raw) return null;
    const parsed = JSON.parse(raw) as { token?: unknown };
    return typeof parsed.token === "string" && parsed.token ? parsed.token : null;
  } catch {
    return null;
  }
}

// ── Antiforgery: pedido uma vez, guardado só em memória ─────────────────────

let antiforgeryToken: Promise<string | null> | null = null;

function fetchAntiforgeryToken(): Promise<string | null> {
  if (!antiforgeryToken) {
    antiforgeryToken = (async () => {
      try {
        const res = await fetch(`${API_BASE_URL}/antiforgery/token`);
        if (!res.ok) return null; // desabilitado no backend: segue sem
        const body = (await res.json()) as { token?: unknown };
        return typeof body.token === "string" ? body.token : null;
      } catch {
        return null;
      }
    })();
  }
  return antiforgeryToken;
}

// ── O cliente de actions ─────────────────────────────────────────────────────

export class ActionCallError extends Error {
  readonly status: number;
  constructor(message: string, status: number) {
    super(message);
    this.status = status;
  }
}

export function createActionClient<
  A extends Record<string, ClientActionShape>,
>(): ActionClient<A> {
  const call = async (action: string, args: unknown): Promise<unknown> => {
    const headers: Record<string, string> = {
      "content-type": "application/json",
    };
    const bearer = sessionToken();
    if (bearer) headers["authorization"] = `Bearer ${bearer}`;
    const xsrf = await fetchAntiforgeryToken();
    if (xsrf) headers["x-xsrf-token"] = xsrf;

    const res = await fetch(`${API_BASE_URL}/actions`, {
      method: "POST",
      headers,
      body: JSON.stringify({ action, args: args ?? {} }),
    });
    const body: unknown = await res.json().catch(() => null);
    if (!res.ok) {
      const message =
        body && typeof body === "object" && "error" in body
          ? String((body as { error: unknown }).error)
          : `A chamada ${action} falhou (HTTP ${res.status}).`;
      throw new ActionCallError(message, res.status);
    }
    return body;
  };

  return new Proxy(
    {},
    {
      get: (_target, prop) => {
        if (typeof prop !== "string") return undefined;
        return (args: unknown) => call(prop, args);
      },
    },
  ) as ActionClient<A>;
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

// ── QueryClient compartilhado (o mesmo papel do spaceQueryClient) ──────────

export const spaceQueryClient = new QueryClient({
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

/** Lê um File/Blob para o formato que as actions esperam: base64 + mime. */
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
