import * as Sentry from "@sentry/react";
import { getRuntimeConfig } from "./space-sdk/client";

let started = false;

function hash(value: string): string {
  let h1 = 0xdeadbeef;
  let h2 = 0x41c6ce57;
  for (let i = 0; i < value.length; i++) {
    const ch = value.charCodeAt(i);
    h1 = Math.imul(h1 ^ ch, 2654435761);
    h2 = Math.imul(h2 ^ ch, 1597334677);
  }
  h1 = Math.imul(h1 ^ (h1 >>> 16), 2246822507);
  h1 ^= Math.imul(h2 ^ (h2 >>> 13), 3266489909);
  h2 = Math.imul(h2 ^ (h2 >>> 16), 2246822507);
  h2 ^= Math.imul(h1 ^ (h1 >>> 13), 3266489909);
  return (h2 >>> 0).toString(16).padStart(8, "0") +
    (h1 >>> 0).toString(16).padStart(8, "0");
}

function redact(value: string): string {
  return value
    .replace(
      /\beyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\b/g,
      "[redacted-jwt]",
    )
    .replace(/\bBearer\s+[A-Za-z0-9._~+/=-]+/gi, "Bearer [redacted]")
    .replace(
      /([?&](?:code|token|access_token|refresh_token|id_token|secret|password)=)[^&\s]+/gi,
      "$1[redacted]",
    )
    .replace(
      /\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}\b/g,
      (email) => `email#${hash(email.toLowerCase()).slice(0, 12)}`,
    );
}

export async function initSentry(): Promise<void> {
  if (started) return;
  started = true;

  const config = await getRuntimeConfig().catch(() => null);
  const dsn =
    config?.sentryDsn ??
    (import.meta.env["VITE_SENTRY_DSN"] as string | undefined);
  if (!dsn) return;

  Sentry.init({
    dsn,
    environment: import.meta.env.MODE,
    integrations: [
      Sentry.browserTracingIntegration(),
      Sentry.replayIntegration({
        maskAllText: true,
        blockAllMedia: true,
      }),
    ],

    tracesSampleRate: import.meta.env.DEV ? 1.0 : 0.1,

    replaysSessionSampleRate: 0,
    replaysOnErrorSampleRate: 1.0,

    beforeBreadcrumb: (breadcrumb) => {
      if (breadcrumb.message)
        breadcrumb.message = redact(breadcrumb.message);
      if (breadcrumb.data)
        for (const key of Object.keys(breadcrumb.data)) {
          const value = breadcrumb.data[key];
          if (typeof value === "string")
            breadcrumb.data[key] = redact(value);
        }
      return breadcrumb;
    },
    beforeSend: (event) => {
      if (event.message) event.message = redact(event.message);
      for (const exception of event.exception?.values ?? [])
        if (exception.value)
          exception.value = redact(exception.value);
      if (event.request?.url)
        event.request.url = redact(event.request.url);
      if (event.request?.query_string)
        event.request.query_string = redact(
          String(event.request.query_string),
        );
      if (event.request) {
        delete event.request.data;
        delete event.request.cookies;
      }
      return event;
    },
  });

  (window as unknown as Record<string, unknown>)["__farolmlSentryTest"] =
    () => {
      Sentry.captureException(
        new Error("FarolML frontend Sentry test error"),
      );
    };
}
