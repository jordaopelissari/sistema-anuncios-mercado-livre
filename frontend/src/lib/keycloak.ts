// Login via Keycloak (etapa 32).
//
// There is no username/password form in this front: entering goes
// straight to Keycloak's login page (realm MP-IA, public client
// `mpia-front`, Authorization Code + PKCE S256). The flow:
//
//   1. "Acessar o sistema" → startKeycloakLogin(): generates state +
//      code_verifier (sessionStorage only) and redirects to
//      {keycloak}/realms/MP-IA/protocol/openid-connect/auth.
//   2. Keycloak authenticates and returns ?code=…&state=… to the front root.
//   3. The App (on open) calls handleKeycloakCallback(): checks the
//      state, exchanges the code for access_token (+ refresh_token and
//      id_token) at the token endpoint and stores the session; then it
//      calls GET /api/auth/me for username, role and store.
//   4. "Esqueci minha senha" lives on Keycloak's own login page
//      (doForgotPassword link): the reset e-mail comes from Keycloak's
//      SMTP (in dev, MailHog at http://localhost:8025).
//   5. Logout clears the local session and ends the SSO session at
//      Keycloak directly — end_session_endpoint with id_token_hint,
//      no Keycloak confirmation page — back to the public home.
//
// Keycloak URLs come from config.json at runtime (see
// lib/space-sdk/client.ts) — no hardcoded URL here.

import {
  SESSION_KEY,
  getRuntimeConfig,
  readStoredSession,
  resetAntiforgeryToken,
} from "./space-sdk/client";

const STATE_KEY = "mpia-kc-state";

/** The site's current appearance, for the Keycloak login theme
 *  (Jordao, 2026-12-17): the login must open in the same theme the
 *  person picked on the sun/moon toggle — claro with claro, escuro
 *  with escuro. It travels as the `farolml_theme` query parameter;
 *  the mpia theme script reads it, applies the matching palette and
 *  persists it in a cookie on the Keycloak domain, so forgot-password
 *  and logout keep the theme even though Keycloak drops unknown
 *  parameters along the flow. */
function themeParam(): "claro" | "escuro" {
  try {
    return window.localStorage.getItem("farolml-appearance") === "branco"
      ? "claro"
      : "escuro";
  } catch {
    return "escuro";
  }
}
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
export async function startKeycloakLogin(options?: {
  /** "google" pula a tela do Keycloak e vai direto ao Google. */
  identityProvider?: string;
  loginHint?: string;
}): Promise<void> {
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
    farolml_theme: themeParam(),
  });
  if (options?.identityProvider)
    params.set("kc_idp_hint", options.identityProvider);
  if (options?.loginHint) params.set("login_hint", options.loginHint);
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
  idToken: string | null;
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
    id_token?: string;
  };
  if (!data.access_token) return null;
  return {
    accessToken: data.access_token,
    refreshToken: data.refresh_token ?? null,
    expiresIn: data.expires_in ?? null,
    idToken: data.id_token ?? null,
  };
}

/** URL da página "Esqueci minha senha" do Keycloak. */
export async function forgotPasswordUrl(): Promise<string> {
  const cfg = await getRuntimeConfig();
  const params = new URLSearchParams({
    client_id: cfg.keycloakClientId,
    redirect_uri: window.location.origin + "/",
    farolml_theme: themeParam(),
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

/** Ends the local session and the SSO session at Keycloak, directly:
 *  end_session_endpoint with id_token_hint logs out without Keycloak's
 *  confirmation page, then returns to the public home. Without a saved
 *  id_token (e.g. a session from before it was stored) the call falls
 *  back to client_id only, which may show the confirmation page. */
export async function logout(idToken?: string | null): Promise<void> {
  // The caller may pass the id_token explicitly: App.handleLogout
  // clears the stored session before calling this, so reading it back
  // from localStorage here would find nothing and the id_token_hint
  // would never be sent (Keycloak then shows its logout confirmation
  // page instead of logging out directly).
  const hint = idToken ?? readStoredSession()?.idToken ?? null;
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
    farolml_theme: themeParam(),
  });
  if (hint) params.set("id_token_hint", hint);
  window.location.assign(
    `${cfg.keycloakUrl}/realms/${cfg.keycloakRealm}/protocol/openid-connect/logout?${params}`,
  );
}
