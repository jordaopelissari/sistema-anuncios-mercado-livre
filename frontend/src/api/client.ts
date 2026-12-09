// Cliente REST tipado do front (etapa 32).
//
// Os mesmos nomes de método de antes (listAds, getStores, …), agora
// implementados como chamadas REST para as rotas da API — sem POST
// /actions, sem mock. Os tipos de cada chamada vivem em ./types.ts.
//
// Uso:
//
//     import { api } from "./api/client";
//     const { ads } = await api.listAds({ storeId, offset, limit });
//
// Os tipos utilitários ApiRequest / ApiResponse continuam funcionando
// como antes (o 1º argumento do método / o retorno dele):
//
//     type Ad = ApiResponse<typeof api, "listAds">["ads"][number];

import { rest } from "../lib/space-sdk/client";
import type {
  AppSettings,
  CredentialRequest,
  Integration,
  ListAdsResponse,
  LookupProduct,
  Me,
  PriceAnalysisResponse,
  ReportResponse,
  RepublishResponse,
  Store,
  SystemStatus,
  UserPermissionsResponse,
} from "./types";

export type ApiRequest<
  C extends Record<string, (args: never) => Promise<unknown>>,
  K extends keyof C,
> = Parameters<C[K]>[0];

export type ApiResponse<
  C extends Record<string, (args: never) => Promise<unknown>>,
  K extends keyof C,
> = Awaited<ReturnType<C[K]>>;

type AdUpsertArgs = {
  storeId?: string;
  title?: string;
  photoKey?: string | null;
  price?: number | null;
  stock?: number | null;
  sku?: string | null;
  barcode?: string | null;
  partNumber?: string | null;
  oemCode?: string | null;
  mlId?: string | null;
  stage?: string;
  notes?: string | null;
};

export const api = {
  // ── Auth ────────────────────────────────────────────────────────────────
  getMe: () => rest<Me>("GET", "/api/auth/me"),

  // ── Anúncios ────────────────────────────────────────────────────────────
  listAds: (args: {
    storeId: string;
    offset?: number;
    limit?: number;
    stage?: string;
    search?: string;
    sort?: string;
  }) =>
    rest<ListAdsResponse>("GET", "/api/anuncios", {
      query: {
        storeId: args.storeId,
        offset: args.offset,
        limit: args.limit,
        stage: args.stage,
        search: args.search,
        sort: args.sort,
      },
    }),
  getAd: (args: { id: number }) =>
    rest<import("./types").Ad>("GET", `/api/anuncios/${args.id}`),
  createAd: (args: AdUpsertArgs & { storeId: string }) =>
    rest<{ id: number }>("POST", "/api/anuncios", { body: args }),
  updateAd: (args: AdUpsertArgs & { id: number }) => {
    const { id, ...body } = args;
    return rest<{ ok: boolean }>("PUT", `/api/anuncios/${id}`, { body });
  },
  setAdStage: (args: { id: number; stage: string }) =>
    rest<{ ok: boolean }>("PATCH", `/api/anuncios/${args.id}/estagio`, {
      body: { stage: args.stage },
    }),
  deleteAd: (args: { id: number }) =>
    rest<{ ok: boolean }>("DELETE", `/api/anuncios/${args.id}`),
  seedExampleAds: (args: { storeId: string }) =>
    rest<{ seeded: number }>("POST", "/api/anuncios/seed-exemplo", {
      body: { storeId: args.storeId },
    }),
  seedPlatform: () =>
    rest<{ stores: number; users: number; ads: number }>(
      "GET",
      "/api/sistema/seed-plataforma",
    ),
  seedUniaoCatalog300: () =>
    rest<{ added: number; total: number }>(
      "POST",
      "/api/anuncios/seed-catalogo-uniao",
      { body: {} },
    ),

  // ── Relatórios e republicação ───────────────────────────────────────────
  getReportAds: (args: {
    storeId: string;
    report: string;
    offset: number;
    limit: number;
    sort?: string;
  }) =>
    rest<ReportResponse>("GET", "/api/relatorios", {
      query: {
        storeId: args.storeId,
        report: args.report,
        offset: args.offset,
        limit: args.limit,
        sort: args.sort,
      },
    }),
  getRepublishQueue: (args: {
    storeId: string;
    offset: number;
    limit: number;
    sort?: string;
  }) =>
    rest<ReportResponse>("GET", "/api/republicar/fila", {
      query: {
        storeId: args.storeId,
        offset: args.offset,
        limit: args.limit,
        sort: args.sort,
      },
    }),
  getRepublishCount: (args: { storeId: string }) =>
    rest<{ count: number }>("GET", "/api/republicar/contagem", {
      query: { storeId: args.storeId },
    }),
  republishAdsWithNewIdentity: (args: { storeId: string; ids: number[] }) =>
    rest<RepublishResponse>("POST", "/api/republicar", { body: args }),

  // ── Lojas e banner ──────────────────────────────────────────────────────
  getStores: () => rest<{ stores: Store[] }>("GET", "/api/lojas"),
  getBanner: (args: { storeId: string }) =>
    rest<{ banner: import("./types").Banner }>(
      "GET",
      `/api/lojas/${args.storeId}/banner`,
    ),
  updateBanner: (args: {
    storeId: string;
    storeName: string;
    tagline: string;
    theme: string;
    logo: string;
  }) => {
    const { storeId, ...body } = args;
    return rest<{ ok: boolean }>("PUT", `/api/lojas/${storeId}/banner`, {
      body,
    });
  },
  uploadBannerLogo: (args: {
    storeId: string;
    dataBase64: string;
    mimeType: string;
  }) => {
    const { storeId, ...body } = args;
    return rest<{ ok: boolean }>("POST", `/api/lojas/${storeId}/logo`, {
      body,
    });
  },
  saveStoreManager: (args: { storeId: string; username: string; email: string }) => {
    const { storeId, ...body } = args;
    return rest<{
      ok: boolean;
      username: string;
      email: string;
      registered: boolean;
      senha_gerada: string | null;
      keycloak_provisioned: boolean;
    }>("POST", `/api/lojas/${storeId}/gestor`, { body });
  },
  replaceStoreManager: (args: {
    storeId: string;
    newManagerUsername: string;
  }) => {
    const { storeId, ...body } = args;
    return rest<{
      ok: boolean;
      wiped_users: number;
      senha_gerada: string;
      keycloak_provisioned: boolean;
    }>("POST", `/api/lojas/${storeId}/gestor/trocar`, { body });
  },
  setStoreActive: (args: {
    storeId: string;
    active: boolean;
    reason?: string | null;
  }) => {
    const { storeId, ...body } = args;
    return rest<{ ok: boolean }>("PATCH", `/api/lojas/${storeId}/ativa`, {
      body,
    });
  },
  setStoreManagerDisabled: (args: { storeId: string; disabled: boolean }) => {
    const { storeId, ...body } = args;
    return rest<{ ok: boolean }>(
      "PATCH",
      `/api/lojas/${storeId}/gestor/acesso`,
      { body },
    );
  },

  // ── Usuários e credenciais ──────────────────────────────────────────────
  getUserPermissions: (args: { storeId: string }) =>
    rest<UserPermissionsResponse>(
      "GET",
      `/api/lojas/${args.storeId}/usuarios`,
    ),
  createUser: (args: { storeId: string; username: string; email: string }) => {
    const { storeId, ...body } = args;
    return rest<{
      ok: boolean;
      username: string;
      senha_gerada: string;
      keycloak_provisioned: boolean;
    }>("POST", `/api/lojas/${storeId}/usuarios`, { body });
  },
  updateUserPermissions: (args: {
    storeId: string;
    username: string;
    createAds?: boolean;
    publishAds?: boolean;
    changePrice?: boolean;
    editIdentity?: boolean;
    editBanner?: boolean;
    editMargin?: boolean;
    editPhotoLimit?: boolean;
    editAiThreshold?: boolean;
    validatePrice?: boolean;
    viewReports?: boolean;
  }) => {
    const { storeId, username, ...body } = args;
    return rest<{ ok: boolean }>(
      "PATCH",
      `/api/lojas/${storeId}/usuarios/${encodeURIComponent(username)}/permissoes`,
      { body },
    );
  },
  createCredentialRequest: (args: {
    storeId: string;
    kind: string;
    newUsername?: string | null;
  }) =>
    rest<{ ok: boolean; id: number }>("POST", "/api/credenciais/solicitacoes", {
      body: args,
    }),
  listCredentialRequests: () =>
    rest<{ requests: CredentialRequest[] }>(
      "GET",
      "/api/credenciais/solicitacoes",
    ),
  resolveCredentialRequest: (args: { id: number; approve: boolean }) =>
    rest<{ ok: boolean; nova_senha: string | null }>(
      "POST",
      `/api/credenciais/solicitacoes/${args.id}/resolver`,
      { body: { approve: args.approve } },
    ),

  // ── Configurações ───────────────────────────────────────────────────────
  getSettings: (args: { storeId?: string }) =>
    rest<{ settings: AppSettings }>("GET", "/api/configuracoes", {
      query: { storeId: args.storeId },
    }),
  updateSettings: (args: {
    cadastroStartField?: string;
    appearance?: string;
    pageSize?: number;
    pricePageSize?: number;
    reportPageSize?: number;
    republishPageSize?: number;
    salesFeePercent?: number;
    adTemplateEnabled?: boolean;
    adTemplateHtml?: string | null;
    storeId?: string;
    photoLimitPerAd?: number;
    photoLimitMax?: number;
    aiConfidenceThreshold?: number;
  }) =>
    rest<{
      ok: boolean;
      template_changed: boolean;
      template_version: number;
    }>("PUT", "/api/configuracoes", { body: args }),

  // ── Sistema / integração ────────────────────────────────────────────────
  getIntegration: () => rest<Integration>("GET", "/api/sistema/integracao"),
  getSystemStatus: () => rest<SystemStatus>("GET", "/api/sistema/status"),

  // ── Preços e catálogo ───────────────────────────────────────────────────
  lookupByCode: (args: { mode: string; code: string }) =>
    rest<{ found: boolean; product: LookupProduct | null }>(
      "GET",
      "/api/catalogo/lookup",
      { query: { mode: args.mode, code: args.code } },
    ),
  seedPriceCatalog: (args: { storeId: string }) =>
    rest<{ added: number; assigned: number; total: number }>(
      "POST",
      "/api/precos/catalogo/seed",
      { body: { storeId: args.storeId } },
    ),
  getPriceAnalysis: (args: { storeId: string }) =>
    rest<PriceAnalysisResponse>("GET", "/api/precos/analise", {
      query: { storeId: args.storeId },
    }),
  applyPriceCorrections: (args: {
    corrections: Array<{ id: number; price: number }>;
  }) =>
    rest<{
      results: Array<{ id: number; ml_updated: boolean; message: string }>;
    }>("POST", "/api/precos/correcoes", { body: args }),

  // ── IA de catalogação ───────────────────────────────────────────────────
  identify: (args: { fotoKey?: string | null; sku?: string | null }) =>
    rest<{
      titulo: string;
      confianca: number;
      precisa_segunda_opiniao: boolean;
      part_number: string | null;
      oem: string | null;
      observacao: string;
    }>("POST", "/api/ia/identificar", { body: args }),
};
