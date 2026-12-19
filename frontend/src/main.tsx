import { QueryClientProvider } from "@tanstack/react-query";
import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import * as Sentry from "@sentry/react";
import { App } from "./App";
import { ErrorPage } from "./features/home/ErrorPage";
import { startAnimatedFavicon } from "./lib/animatedFavicon";
import { initSentry } from "./lib/sentry";
import { spaceQueryClient } from "./lib/space-sdk/client";
import "./theme.css";

const rootEl = document.getElementById("root");
if (!rootEl) {
  throw new Error("missing #root element in index.html");
}

void initSentry();
startAnimatedFavicon();

const pathname = window.location.pathname.replace(/\/+$/, "") || "/";
const isAppRoute = pathname === "/" || pathname === "/index.html";

createRoot(rootEl).render(
  <StrictMode>
    <QueryClientProvider client={spaceQueryClient}>
      <Sentry.ErrorBoundary
        fallback={
          <div style={{ padding: 24, fontFamily: "system-ui, sans-serif" }}>
            <h1>Algo deu errado.</h1>
            <p>
              O erro foi registrado. Recarregue a página para continuar.
            </p>
          </div>
        }
      >
        {isAppRoute ? <App /> : <ErrorPage />}
      </Sentry.ErrorBoundary>
    </QueryClientProvider>
  </StrictMode>,
);
