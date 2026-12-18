import * as Sentry from "@sentry/react";
import { getRuntimeConfig } from "./space-sdk/client";

let started = false;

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

  });

  (window as unknown as Record<string, unknown>)["__farolmlSentryTest"] =
    () => {
      Sentry.captureException(
        new Error("FarolML frontend Sentry test error"),
      );
    };
}
