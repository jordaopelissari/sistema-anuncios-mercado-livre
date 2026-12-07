// Cliente RPC tipado do front.
//
// Os tipos vêm direto de `server/src/actions.ts` — sem codegen:
// `import type { Actions }` é só tipo (apagado na compilação), então o
// bundle do cliente nunca carrega o runtime do servidor. Cada chamada
// vira um POST para a base URL configurada (mock ou backend real — ver
// lib/space-sdk/client.ts), com Bearer + antiforgery.

import type { Actions } from "../../server/src/actions";
import { createActionClient } from "@hatch/space-sdk/client";

export const api = createActionClient<typeof Actions>();

// Reexportados por conveniência:
//
//     import { api, type ApiResponse } from "./api/client";
//     type Ad = ApiResponse<typeof api, "listAds">["ads"][number];
export type { ApiRequest, ApiResponse } from "@hatch/space-sdk/client";
