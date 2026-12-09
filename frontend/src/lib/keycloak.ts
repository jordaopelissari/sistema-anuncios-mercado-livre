// Login via Keycloak (etapa 32).
//
// Não há mais formulário de usuário/senha neste front: a página de login
// É a do Keycloak (realm MP-IA, client público `mpia-front`, Authorization
// Code + PKCE S256). O fluxo:
//
//   1. Entrar → startKeycloakLogin(): gera state + code_verifier (só em
//      sessionStorage), redireciona para
//      {keycloak}/realms/MP-IA/protocol/openid-connect/auth.
//   2. O Keycloak autentica e devolve ?code=…&state=… para a raiz do front.
//   3. O App (na abertura) chama handleKeycloakCallback(): confere o
//      state, troca o code pelo access_token (+ refresh_token) no token
//      endpoint e guarda a sessão; depois chama GET /api/auth/me para
//      saber username, papel e loja.
//   4. "Esqueci minha senha" abre a página de redefinição do Keycloak
//      (login-actions/reset-credentials) — o e-mail sai pelo SMTP do
//      Keycloak (em dev, MailHog em http://localhost:8025).
//   5. Sair limpa a sessão local e encerra a sessão SSO no Keycloak
//      (post_logout_redirect_uri de volta para o front).
//
// As URLs do Keycloak vêm do config.json em tempo de execução (ver
// lib/space-sdk/client.ts) — nada de URL chapada no código.

import {
  SESSION_KEY,
  getRuntimeConfig,
  resetAntiforgeryToken,
} from "./space-sdk/client";

const STATE_KEY = "mpia-kc-state";
const VERIFIER_KEY = "mpia-kc-verifier";

function base64Url(bytes: Uint8Array): string {
  let binary = "";
  for (const b of bytes) binary += String.fromCharCode(b);
  return btoa(binary).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
}

async function sha256Base64Url(text: string): Promise<string> {
  const digest = await crypto.subtle.digest(
    "SHA-256",
    new TextEncoder().encode(text),
  );
  return base64Url(new Uint8Array(digest));
}

function randomString(bytes = 32): string {
  return base64Url(crypto.getRandomValues(new Uint8Array(bytes)));
}

/** Redireciona para a página de login do Keycloak. */
export async function startKeycloakLogin(): Promise<void> {
  const cfg = await getRuntimeConfig();
  const state = randomString();
  const verifier = randomString(48);
  const challenge = await sha256Base64Url(verifier);
  try {
    sessionStorage.setItem(STATE_KEY, state);
    sessionStorage.setItem(VERIFIER_KEY, verifier);
  } catch {
    // sessionStorage indisponível — o callback vai falhar com state inválido
  }
  const params = new URLSearchParams({
    client_id: cfg.keycloakClientId,
    redirect_uri: window.location.origin + "/",
    response_type: "code",
    scope: "openid email profile",
    state,
    code_challenge: challenge,
    code_challenge_method: "S256",
  });
  window.location.assign(
    `${cfg.keycloakUrl}/realms/${cfg.keycloakRealm}/protocol/openid-connect/auth?${params}`,
  );
}

/** Há um ?code=…&state=… do Keycloak na URL atual? */
export function hasKeycloakCallback(): boolean {
  const params = new URLSearchParams(window.location.search);
  return params.has("code") && params.has("state");
}

/**
 * Troca o code pelo access_token. Devolve os tokens (ou null se o state
 * não confere / a troca falhar) e limpa a URL (?code=…&state=…).
 */
export async function handleKeycloakCallback(): Promise<{
  accessToken: string;
  refreshToken: string | null;
  expiresIn: number | null;
} | null> {
  const params = new URLSearchParams(window.location.search);
  const code = params.get("code");
  const state = params.get("state");
  // Limpa a URL antes de qualquer coisa: o code não pode ficar no histórico.
  window.history.replaceState(null, "", window.location.pathname);
  if (!code || !state) return null;
  let savedState: string | null = null;
  let verifier: string | null = null;
  try {
    savedState = sessionStorage.getItem(STATE_KEY);
    verifier = sessionStorage.getItem(VERIFIER_KEY);
    sessionStorage.removeItem(STATE_KEY);
    sessionStorage.removeItem(VERIFIER_KEY);
  } catch {
    // sem sessionStorage não há como conferir o state
  }
  if (!savedState || savedState !== state || !verifier) return null;
  const cfg = await getRuntimeConfig();
  const body = new URLSearchParams({
    grant_type: "authorization_code",
    client_id: cfg.keycloakClientId,
    code,
    redirect_uri: window.location.origin + "/",
    code_verifier: verifier,
  });
  const res = await fetch(
    `${cfg.keycloakUrl}/realms/${cfg.keycloakRealm}/protocol/openid-connect/token`,
    {
      method: "POST",
      headers: { "content-type": "application/x-www-form-urlencoded" },
      body,
    },
  );
  if (!res.ok) return null;
  const data = (await res.json()) as {
    access_token?: string;
    refresh_token?: string;
    expires_in?: number;
  };
  if (!data.access_token) return null;
  return {
    accessToken: data.access_token,
    refreshToken: data.refresh_token ?? null,
    expiresIn: data.expires_in ?? null,
  };
}

/** URL da página "Esqueci minha senha" do Keycloak. */
export async function forgotPasswordUrl(): Promise<string> {
  const cfg = await getRuntimeConfig();
  const params = new URLSearchParams({
    client_id: cfg.keycloakClientId,
    redirect_uri: window.location.origin + "/",
  });
  return (
    `${cfg.keycloakUrl}/realms/${cfg.keycloakRealm}/login-actions/reset-credentials?${params}`
  );
}

/** Conta do Keycloak (para trocar a própria senha, ver o perfil, …). */
export async function keycloakAccountUrl(): Promise<string> {
  const cfg = await getRuntimeConfig();
  return `${cfg.keycloakUrl}/realms/${cfg.keycloakRealm}/account/`;
}

/** Encerra a sessão local e a sessão SSO no Keycloak. */
export async function logout(): Promise<void> {
  try {
    window.localStorage.removeItem(SESSION_KEY);
  } catch {
    // ignore
  }
  resetAntiforgeryToken();
  const cfg = await getRuntimeConfig();
  const params = new URLSearchParams({
    client_id: cfg.keycloakClientId,
    post_logout_redirect_uri: window.location.origin + "/",
  });
  window.location.assign(
    `${cfg.keycloakUrl}/realms/${cfg.keycloakRealm}/protocol/openid-connect/logout?${params}`,
  );
}
