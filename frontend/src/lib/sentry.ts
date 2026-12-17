// ─────────────────────────────────────────────────────────────────────────────
// Sentry do front (projeto farolml-frontend): erros de render/JS + tracing.
//
// O DSN vem do config.json em tempo de execução (campo sentryDsn, sem
// rebuild) ou da variável de build VITE_SENTRY_DSN. Sem DSN, o Sentry
// fica desligado e nada é enviado. DSN não é segredo de login — é o
// endereço público de ingestão do projeto; token de autenticação nunca
// entra no front.
//
// Privacidade: sem PII padrão, replay só em erro e com texto mascarado
// e mídia bloqueada. A home pública deslogada não chama API por causa
// do Sentry: ele só observa erros e navegação da própria página.
// ─────────────────────────────────────────────────────────────────────────────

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
    // Dev: tudo amostrado para validar. Produção: 10% das transações.
    tracesSampleRate: import.meta.env.DEV ? 1.0 : 0.1,
    // Replay só quando dá erro (sessão comum: 0), para não pesar.
    replaysSessionSampleRate: 0,
    replaysOnErrorSampleRate: 1.0,
    // Sem PII: o SDK do navegador nao envia dado pessoal por padrao.
  });

  // Gatilho manual de teste (console do navegador):
  //   window.__farolmlSentryTest()
  // Dispara um erro capturado para conferir a chegada no Sentry.
  (window as unknown as Record<string, unknown>)["__farolmlSentryTest"] =
    () => {
      Sentry.captureException(
        new Error("FarolML frontend Sentry test error"),
      );
    };
}
