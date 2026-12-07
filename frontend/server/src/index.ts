// ─────────────────────────────────────────────────────────────────────────────
// Servidor local do mock — o "endpoint fictício" em http://localhost:5057.
//
// Precisa de SQLite? NÃO. Este servidor lê e grava DIRETO no JSON:
//
//   1. Na subida, lê o arquivo de salvamento do mock (data/mock.json)
//      e carrega as tabelas em memória (json-db.ts). Se o arquivo não
//      existir, a plataforma é semeada do zero (seedPlatform).
//   2. Expõe as MESMAS actions do sistema (server/src/actions.ts) por
//      POST /actions  { "action": "listAds", "args": { ... } }
//      validando a entrada com o schema Zod de cada action.
//   3. Toda escrita (insert/update/remove) regrava o data/mock.json —
//      configurações, lojas, usuários e liberações, credenciais (só o
//      HASH da senha), solicitações, anúncios, catálogos, padrões e as
//      imagens em base64. O front nunca lê o arquivo direto: ele fala
//      com este endpoint, e é o endpoint que mexe no JSON.
//   4. Serve os arquivos de blob (logo do banner) e o diálogo antiforgery
//      (token fixo — no mock ele pode ficar desabilitado ou responder
//      sempre o mesmo token; ver README).
//
// Rodar:  bun run server/src/index.ts        (porta: MOCK_PORT ou 5057)
// ─────────────────────────────────────────────────────────────────────────────

import { existsSync } from "node:fs";
import { mkdir, readFile, writeFile } from "node:fs/promises";
import { writeFileSync } from "node:fs";
import { dirname, join, normalize } from "node:path";
import { Actions } from "./actions";
import { JsonDatabase } from "./json-db";
import { applyMockDocument, parseMockDocument } from "./mock-json";
import type { ActionDefinition, Ctx } from "./space-sdk";

const SERVER_DIR = join(import.meta.dir, "..");
const ROOT_DIR = join(SERVER_DIR, "..");
const DATA_DIR = join(ROOT_DIR, "data");
const BLOBS_DIR = join(DATA_DIR, "blobs");
const MOCK_JSON_PATH = join(DATA_DIR, "mock.json");
const PORT = Number(process.env["MOCK_PORT"] ?? process.env["PORT"] ?? 5057);
const PUBLIC_BASE = `http://localhost:${PORT}`;
// No mock o antiforgery é opcional: este servidor responde sempre o mesmo
// token (o sistema aceita token fixo ou antiforgery desabilitado).
const ANTIFORGERY_TOKEN = "<MASKED_SECRET_001>";

// ── O "banco": tabelas em memória + o arquivo JSON ──────────────────────────

const db = new JsonDatabase();
// Toda vez que uma action salva o documento, o texto vai para o arquivo.
db.onSaveDocument = (text) => {
  writeFileSync(MOCK_JSON_PATH, text);
};

// ── Blobs (arquivos que o backend envia; o front nunca empurra arquivo) ─────

function blobPath(key: string): string {
  const safe = normalize(key).replace(/^(\.\.(\/|\\|$))+/, "");
  return join(BLOBS_DIR, safe);
}

const blobs: Ctx["blobs"] = {
  async put(key, bytes, options) {
    const path = blobPath(key);
    await mkdir(dirname(path), { recursive: true });
    await writeFile(path, bytes);
    await writeFile(`${path}.mime`, options?.contentType ?? "application/octet-stream");
  },
  async getUrl(key) {
    return `${PUBLIC_BASE}/blobs/${key}`;
  },
};

// ── Contexto das actions ─────────────────────────────────────────────────────

const ctx: Ctx = {
  db: () => db,
  blobs,
  invalidateQueries: () => {
    // Servidor local: o front se atualiza pelas próprias mutations
    // (React Query) e pela conferência periódica das publicações.
  },
};

// ── Carga inicial: o JSON vira as tabelas em memória ────────────────────────

async function refreshMockJsonFile(): Promise<void> {
  try {
    const result = (await Actions.getMockDocument.handler(ctx, {})) as {
      json: string;
    };
    await writeFile(MOCK_JSON_PATH, result.json);
  } catch {
    // O espelho nunca derruba a chamada que o gerou; a próxima escrita
    // (ou a próxima leitura do documento) o reconstrói.
  }
}

await mkdir(DATA_DIR, { recursive: true });
if (existsSync(MOCK_JSON_PATH)) {
  try {
    const parsed: unknown = JSON.parse(
      await readFile(MOCK_JSON_PATH, "utf8"),
    );
    await applyMockDocument(ctx, parseMockDocument(parsed));
  } catch (error) {
    console.error("Não consegui carregar o data/mock.json:", error);
  }
}
if (db.isEmpty()) {
  await Actions.seedPlatform.handler(ctx, {} as never).catch(() => undefined);
}
await refreshMockJsonFile();

// ── HTTP ─────────────────────────────────────────────────────────────────────

const CORS_HEADERS = {
  "access-control-allow-origin": "*",
  "access-control-allow-headers": "authorization, content-type, x-xsrf-token",
  "access-control-allow-methods": "GET, POST, OPTIONS",
};

function jsonResponse(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "content-type": "application/json; charset=utf-8", ...CORS_HEADERS },
  });
}

async function handleAction(request: Request): Promise<Response> {
  let payload: { action?: string; args?: unknown };
  try {
    payload = (await request.json()) as typeof payload;
  } catch {
    return jsonResponse({ error: "Corpo da chamada não é um JSON válido." }, 400);
  }
  const name = payload.action ?? "";
  const definition = (Actions as Record<string, ActionDefinition>)[name];
  if (!definition) {
    return jsonResponse({ error: `Action desconhecida: ${name}` }, 404);
  }
  const parsed = definition.request.safeParse(payload.args ?? {});
  if (!parsed.success) {
    return jsonResponse(
      { error: "Dados inválidos para esta chamada.", issues: parsed.error.issues },
      400,
    );
  }
  try {
    const result = await definition.handler(ctx, parsed.data as never);
    // Toda escrita alimenta o JSON do mock (insert/update/remove).
    if (!name.startsWith("get") && !name.startsWith("list")) {
      await refreshMockJsonFile();
    }
    return jsonResponse(result);
  } catch (error) {
    const message = error instanceof Error ? error.message : "Erro inesperado.";
    return jsonResponse({ error: message }, 422);
  }
}

const server = Bun.serve({
  port: PORT,
  async fetch(request) {
    const url = new URL(request.url);
    if (request.method === "OPTIONS") {
      return new Response(null, { status: 204, headers: CORS_HEADERS });
    }
    if (url.pathname === "/health") {
      return jsonResponse({ ok: true, servico: "mock", base: PUBLIC_BASE });
    }
    if (url.pathname === "/actions" && request.method === "POST") {
      return handleAction(request);
    }
    if (url.pathname === "/mock.json" && request.method === "GET") {
      await refreshMockJsonFile();
      const text = await readFile(MOCK_JSON_PATH, "utf8");
      return new Response(text, {
        headers: { "content-type": "application/json; charset=utf-8", ...CORS_HEADERS },
      });
    }
    if (url.pathname === "/antiforgery/token" && request.method === "GET") {
      return new Response(JSON.stringify({ token: ANTIFORGERY_TOKEN }), {
        headers: {
          "content-type": "application/json; charset=utf-8",
          "set-cookie": `XSRF-TOKEN=${ANTIFORGERY_TOKEN}; Path=/; SameSite=Lax`,
          ...CORS_HEADERS,
        },
      });
    }
    if (url.pathname === "/antiforgery/validate" && request.method === "POST") {
      return jsonResponse({ ok: true });
    }
    if (url.pathname.startsWith("/blobs/") && request.method === "GET") {
      const key = decodeURIComponent(url.pathname.slice("/blobs/".length));
      const path = blobPath(key);
      if (!existsSync(path)) return new Response("Não encontrado.", { status: 404 });
      const mime = existsSync(`${path}.mime`)
        ? await readFile(`${path}.mime`, "utf8")
        : "application/octet-stream";
      return new Response(await readFile(path), {
        headers: { "content-type": mime.trim(), ...CORS_HEADERS },
      });
    }
    return new Response("Não encontrado.", { status: 404 });
  },
});

console.log(`Mock ouvindo em ${server.url} — POST /actions · GET /mock.json · GET /health`);
