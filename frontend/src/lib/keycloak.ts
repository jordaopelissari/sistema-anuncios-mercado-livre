import {
  clearLegacySession,
  fetchAntiforgeryToken,
  getApiBaseUrl,
  getRuntimeConfig,
  resetAntiforgeryToken,
} from "./space-sdk/client";

function themeParam(): "claro" | "escuro" {
  try {
    return window.localStorage.getItem("farolml-appearance") === "branco"
      ? "claro"
      : "escuro";
  } catch {
    return "escuro";
  }
}

export async function startKeycloakLogin(options?: {
  identityProvider?: string;
  loginHint?: string;
}): Promise<void> {
  clearLegacySession();
  const base = await getApiBaseUrl();
  const params = new URLSearchParams({
    return_url: window.location.origin + "/?login=1",
    theme: themeParam(),
  });
  if (options?.identityProvider)
    params.set("identity_provider", options.identityProvider);
  if (options?.loginHint) params.set("login_hint", options.loginHint);
  window.location.assign(`${base}/api/v1/auth/login?${params}`);
}

export async function startKeycloakAction(
  action: "webauthn-register" | "CONFIGURE_TOTP" | "UPDATE_PASSWORD",
): Promise<void> {
  const base = await getApiBaseUrl();
  const params = new URLSearchParams({
    return_url: window.location.origin + "/?login=1",
    theme: themeParam(),
    action,
  });
  window.location.assign(`${base}/api/v1/auth/login?${params}`);
}

export async function startPasskeyRegistration(): Promise<void> {
  await startKeycloakAction("webauthn-register");
}

export async function keycloakAccountUrl(): Promise<string> {
  const cfg = await getRuntimeConfig();
  return `${cfg.keycloakUrl}/realms/${cfg.keycloakRealm}/account/`;
}

export async function logout(): Promise<void> {
  clearLegacySession();
  const base = await getApiBaseUrl();
  const xsrf = await fetchAntiforgeryToken();
  const headers: Record<string, string> = {
    "content-type": "application/json",
  };
  if (xsrf) headers["x-xsrf-token"] = xsrf;
  try {
    const res = await fetch(
      `${base}/api/v1/auth/logout?theme=${themeParam()}`,
      {
        method: "POST",
        credentials: "include",
        headers,
        body: "{}",
      },
    );
    resetAntiforgeryToken();
    if (res.ok) {
      const body = (await res.json()) as {
        data?: { logout_url?: unknown };
      };
      const logoutUrl = body.data?.logout_url;
      if (typeof logoutUrl === "string" && logoutUrl.length > 0) {
        window.location.assign(logoutUrl);
        return;
      }
    }
  } catch {

  }
  resetAntiforgeryToken();
  window.location.assign(window.location.origin + "/");
}
