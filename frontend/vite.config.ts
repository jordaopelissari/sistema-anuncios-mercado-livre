import { fileURLToPath } from "node:url";
import tailwindcss from "@tailwindcss/vite";
import react from "@vitejs/plugin-react";
import { defineConfig } from "vite";

// Os dois módulos `@hatch/space-sdk/*` são a plataforma original; neste
// pacote eles apontam para os substitutos locais em src/lib/space-sdk/,
// que falam o mesmo protocolo (POST /actions, Bearer + antiforgery).
export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: {
    alias: {
      "@hatch/space-sdk/client": fileURLToPath(
        new URL("./src/lib/space-sdk/client.ts", import.meta.url),
      ),
      "@hatch/space-sdk/fields": fileURLToPath(
        new URL("./src/lib/space-sdk/fields.ts", import.meta.url),
      ),
    },
  },
  server: { port: 5173 },
  // O Docker serve o build de produção com `vite preview` (etapa 23):
  // mesma porta do dev, para nada mudar para quem abre localhost:5173.
  preview: { port: 5173, host: true },
});
