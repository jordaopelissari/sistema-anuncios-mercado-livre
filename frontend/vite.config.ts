import tailwindcss from "@tailwindcss/vite";
import react from "@vitejs/plugin-react";
import { defineConfig } from "vite";

// Front React + Vite (etapa 32): fala só com a API REST real — sem mock,
// sem POST /actions. A base URL da API é resolvida em tempo de execução
// (public/config.json > VITE_API_BASE_URL), então o build não a congela.
export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: { port: 5173 },
  // O Docker serve o build de produção com `vite preview` (etapa 23):
  // mesma porta do dev, para nada mudar para quem abre localhost:5173.
  preview: {
    port: 5173,
    host: true,
    // Never let the browser cache index.html across rebuilds: a stale
    // cached index points at old hashed assets and the user sees the
    // previous identity after updating (Jordao, 2026-12-17).
    headers: { "Cache-Control": "no-store" },
  },
});
