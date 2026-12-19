import {
  SESSION_KEY,
  getRuntimeConfig,
  readStoredSession,
  resetAntiforgeryToken,
} from "./space-sdk/client";

const STATE_KEY = "mpia-kc-state";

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

export async function startKeycloakLogin(options?: {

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

export function hasKeycloakCallback(): boolean {
  const params = new URLSearchParams(window.location.search);
  return params.has("code") && params.has("state");
}

export async function handleKeycloakCallback(): Promise<{
  accessToken: string;
  refreshToken: string | null;
  expiresIn: number | null;
  idToken: string | null;
} | null> {
  const params = new URLSearchParams(window.location.search);
  const code = params.get("code");
  const state = params.get("state");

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

export async function keycloakAccountUrl(): Promise<string> {
  const cfg = await getRuntimeConfig();
  return `${cfg.keycloakUrl}/realms/${cfg.keycloakRealm}/account/`;
}

export async function logout(idToken?: string | null): Promise<void> {

  const hint = idToken ?? readStoredSession()?.idToken ?? null;
  try {
    window.localStorage.removeItem(SESSION_KEY);
  } catch {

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
