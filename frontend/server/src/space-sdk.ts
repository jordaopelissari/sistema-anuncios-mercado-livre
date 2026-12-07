// ─────────────────────────────────────────────────────────────────────────────
// Substituto local do `@hatch/space-sdk` (só o que o servidor usa).
//
// No ambiente original (Muse), esse pacote é da plataforma. Fora dele, o
// servidor só precisa de três coisas:
//
//   1. `z`            — o Zod, reexportado para os schemas das actions.
//   2. `defineAction` — no original, registra a action na plataforma; aqui é
//                       identidade: devolve a definição do jeito que veio, e
//                       quem executa é o `server/src/index.ts`.
//   3. `Ctx`          — o tipo do contexto que cada handler recebe: o
//                       "banco" JSON (json-db.ts — direto no arquivo
//                       data/mock.json, sem SQLite), blobs (arquivos) e
//                       um gancho de invalidação de queries (no servidor
//                       local, vazio — o front já se atualiza pelas
//                       próprias mutations).
//
// Nada aqui tem regra de negócio: é só a "tomada" onde o servidor local
// encaixa nas mesmas actions que rodavam na plataforma.
// ─────────────────────────────────────────────────────────────────────────────

import { z } from "zod";
import type { JsonDatabase } from "./json-db";

export { z };

/** Arquivos binários do servidor (hoje: o logo personalizado do banner). */
export type BlobStore = {
  /** Guarda os bytes sob uma chave e devolve nada; leia com `getUrl`. */
  put: (
    key: string,
    bytes: Uint8Array,
    options?: { contentType?: string },
  ) => Promise<void>;
  /** URL pública (neste servidor) para ler o arquivo da chave. */
  getUrl: (key: string) => Promise<string>;
};

/** Contexto entregue a cada handler de action. */
export type Ctx = {
  // Genérico de propósito: cada action pede `ctx.db<typeof schema>()`
  // e recebe o mesmo JsonDatabase — as "tabelas" são os arrays em
  // memória espelhados no data/mock.json.
  db: <TSchema extends Record<string, unknown>>() => JsonDatabase;
  blobs: BlobStore;
  /** No original, avisa os clientes para recarregar; aqui é um no-op. */
  invalidateQueries: (...args: unknown[]) => void;
};

/** Definição de uma action: schemas de entrada/saída + o handler. */
export type ActionDefinition = {
  description: string;
  request: z.ZodType;
  response: z.ZodType;
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  handler: (ctx: Ctx, args: any) => Promise<any>;
};

export type ActionsModule = Record<string, ActionDefinition>;

/**
 * Registra uma action. No servidor local, apenas devolve a definição —
 * mas o genérico importa: é ele que dá tipo aos `args` de cada handler
 * a partir do schema Zod de request daquela action.
 */
export function defineAction<Req extends z.ZodType, Res extends z.ZodType>(
  definition: {
    description: string;
    request: Req;
    response: Res;
    handler: (ctx: Ctx, args: z.infer<Req>) => Promise<unknown>;
  },
): typeof definition {
  return definition;
}
