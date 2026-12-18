import { useEffect, useRef } from "react";
import type { Appearance } from "../lib/app-helpers";

// Cloudflare Turnstile (captcha) do cadastro público — Jordao,
// 2026-12-18. Só aparece quando há site key no config.json do front
// (turnstileSiteKey); sem chave, o cadastro segue como antes (dev).
// O token é de uso único: quem usa chama reset() depois de cada
// tentativa, senão a segunda validação no backend recusa.

interface TurnstileApi {
  render: (
    element: HTMLElement,
    options: {
      sitekey: string;
      theme: "light" | "dark";
      language: string;
      callback: (token: string) => void;
      "expired-callback": () => void;
      "error-callback": () => void;
    },
  ) => string;
  reset: (widgetId: string) => void;
  remove: (widgetId: string) => void;
}

declare global {
  interface Window {
    turnstile?: TurnstileApi;
  }
}

let scriptPromise: Promise<void> | null = null;

function loadTurnstileScript(): Promise<void> {
  if (window.turnstile) return Promise.resolve();
  if (!scriptPromise) {
    scriptPromise = new Promise((resolve, reject) => {
      const script = document.createElement("script");
      script.src =
        "https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit";
      script.async = true;
      script.onload = () => resolve();
      script.onerror = () => {
        scriptPromise = null;
        reject(new Error("turnstile script"));
      };
      document.head.appendChild(script);
    });
  }
  return scriptPromise;
}

export function TurnstileWidget(props: {
  siteKey: string;
  appearance: Appearance;
  onToken: (token: string) => void;
  resetSignal: number;
}) {
  const containerRef = useRef<HTMLDivElement>(null);
  const widgetIdRef = useRef<string | null>(null);
  const onTokenRef = useRef(props.onToken);
  onTokenRef.current = props.onToken;

  useEffect(() => {
    let cancelled = false;
    void loadTurnstileScript()
      .then(() => {
        if (cancelled || !containerRef.current || !window.turnstile)
          return;
        widgetIdRef.current = window.turnstile.render(
          containerRef.current,
          {
            sitekey: props.siteKey,
            theme: props.appearance === "branco" ? "light" : "dark",
            language: "pt-BR",
            callback: (token) => onTokenRef.current(token),
            "expired-callback": () => onTokenRef.current(""),
            "error-callback": () => onTokenRef.current(""),
          },
        );
      })
      .catch(() => onTokenRef.current(""));
    return () => {
      cancelled = true;
      if (widgetIdRef.current && window.turnstile)
        window.turnstile.remove(widgetIdRef.current);
      widgetIdRef.current = null;
    };
    // Re-renderiza só quando a chave ou o tema mudam; o callback vai
    // pela ref para não remontar o widget a cada tecla do formulário.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [props.siteKey, props.appearance]);

  useEffect(() => {
    if (props.resetSignal > 0 && widgetIdRef.current && window.turnstile) {
      window.turnstile.reset(widgetIdRef.current);
      onTokenRef.current("");
    }
  }, [props.resetSignal]);

  return (
    <div
      ref={containerRef}
      aria-label="Confirmação de que você não é um robô"
      className="flex min-h-[65px] items-center"
    />
  );
}
