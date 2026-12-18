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
  MlConnectionStatus,
  MlImportStatus,
  LookupProduct,
  Me,
  AnswerSuggestion,
  BuyerQuestion,
  CatalogSheetSearchResponse,
  PriceAnalysisResponse,
  PriceQueuesResponse,
  QuestionsResponse,
  ReportResponse,
  RepublishResponse,
  PaymentVerification,
  SignupOptions,
  SignupResponse,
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
  condition?: string;
  catalogProductId?: string;
  catalogListing?: boolean;
};

export const api = {
  // ── Auth ────────────────────────────────────────────────────────────────
  getMe: () => rest<Me>("GET", "/api/v1/auth/me"),

  // ── Cadastro público (Assinar) ──────────────────────────────────────────
  // Rotas públicas: sem Bearer. A verificação de pagamento é consultada
  // antes de criar a loja; hoje o backend sempre entende como pago e
  // devolve o e-mail cadastrado (o checkout real entra nesse gancho).
  getSignupOptions: () =>
    rest<SignupOptions>("GET", "/api/v1/signup/options", { public: true }),
  verifySignupPayment: (args: { email: string; plan: string }) =>
    rest<PaymentVerification>("POST", "/api/v1/signup/payment-verification", {
      body: args,
      public: true,
    }),
  signup: (args: {
    companyName: string;
    ownerName: string;
    email: string;
    password: string;
    plan: string;
    connectionMethod: string;
    secondFactor: string;
    turnstileToken?: string;
  }) => rest<SignupResponse>("POST", "/api/v1/signup", { body: args, public: true }),
  setStorePlan: (args: { storeId: string; plan: string }) =>
    rest<{ ok: boolean }>("PATCH", `/api/v1/companies/${args.storeId}/plan`, {
      body: { plan: args.plan },
    }),
  saveConnection: (args: {
    storeId: string;
    username: string;
    connectionMethod: string;
    secondFactor: string;
  }) => {
    const { storeId, username, ...body } = args;
    return rest<{ ok: boolean }>(
      "PATCH",
      `/api/v1/companies/${storeId}/users/${encodeURIComponent(username)}/connection`,
      { body },
    );
  },

  // ── Anúncios ────────────────────────────────────────────────────────────
  listAds: (args: {
    storeId: string;
    offset?: number;
    limit?: number;
    stage?: string;
    search?: string;
    sort?: string;
  }) =>
    rest<ListAdsResponse>("GET", "/api/v1/ads", {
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
    rest<import("./types").Ad>("GET", `/api/v1/ads/${args.id}`),
  createAd: (args: AdUpsertArgs & { storeId: string }) =>
    rest<{ id: number }>("POST", "/api/v1/ads", { body: args }),
  updateAd: (args: AdUpsertArgs & { id: number }) => {
    const { id, ...body } = args;
    return rest<{ ok: boolean }>("PUT", `/api/v1/ads/${id}`, { body });
  },
  setAdStage: (args: { id: number; stage: string }) =>
    rest<{ ok: boolean }>("PATCH", `/api/v1/ads/${args.id}/stage`, {
      body: { stage: args.stage },
    }),
  deleteAd: (args: { id: number }) =>
    rest<{ ok: boolean }>("DELETE", `/api/v1/ads/${args.id}`),
  seedExampleAds: (args: { storeId: string }) =>
    rest<{ seeded: number }>("POST", "/api/v1/ads/seed-example", {
      body: { storeId: args.storeId },
    }),
  seedPlatform: () =>
    rest<{ stores: number; users: number; ads: number }>(
      "GET",
      "/api/v1/system/seed-platform",
    ),
  seedUniaoCatalog300: () =>
    rest<{ added: number; total: number }>(
      "POST",
      "/api/v1/ads/seed-union-catalog",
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
    rest<ReportResponse>("GET", "/api/v1/reports", {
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
    rest<ReportResponse>("GET", "/api/v1/republish/queue", {
      query: {
        storeId: args.storeId,
        offset: args.offset,
        limit: args.limit,
        sort: args.sort,
      },
    }),
  getRepublishCount: (args: { storeId: string }) =>
    rest<{ count: number }>("GET", "/api/v1/republish/count", {
      query: { storeId: args.storeId },
    }),
  republishAdsWithNewIdentity: (args: { storeId: string; ids: number[] }) =>
    rest<RepublishResponse>("POST", "/api/v1/republish", { body: args }),

  // ── Lojas e banner ──────────────────────────────────────────────────────
  getStores: () => rest<{ stores: Store[] }>("GET", "/api/v1/companies"),
  getBanner: (args: { storeId: string }) =>
    rest<{ banner: import("./types").Banner }>(
      "GET",
      `/api/v1/companies/${args.storeId}/banner`,
    ),
  updateBanner: (args: {
    storeId: string;
    storeName: string;
    tagline: string;
    theme: string;
    logo: string;
  }) => {
    const { storeId, ...body } = args;
    return rest<{ ok: boolean }>("PUT", `/api/v1/companies/${storeId}/banner`, {
      body,
    });
  },
  uploadBannerLogo: (args: {
    storeId: string;
    dataBase64: string;
    mimeType: string;
  }) => {
    const { storeId, ...body } = args;
    return rest<{ ok: boolean }>("POST", `/api/v1/companies/${storeId}/logo`, {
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
    }>("POST", `/api/v1/companies/${storeId}/manager`, { body });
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
    }>("POST", `/api/v1/companies/${storeId}/manager/replace`, { body });
  },
  setStoreActive: (args: {
    storeId: string;
    active: boolean;
    reason?: string | null;
  }) => {
    const { storeId, ...body } = args;
    return rest<{ ok: boolean }>("PATCH", `/api/v1/companies/${storeId}/active`, {
      body,
    });
  },
  setStoreManagerDisabled: (args: { storeId: string; disabled: boolean }) => {
    const { storeId, ...body } = args;
    return rest<{ ok: boolean }>(
      "PATCH",
      `/api/v1/companies/${storeId}/manager/access`,
      { body },
    );
  },

  // ── Usuários e credenciais ──────────────────────────────────────────────
  getUserPermissions: (args: { storeId: string }) =>
    rest<UserPermissionsResponse>(
      "GET",
      `/api/v1/companies/${args.storeId}/users`,
    ),
  createUser: (args: { storeId: string; username: string; email: string }) => {
    const { storeId, ...body } = args;
    return rest<{
      ok: boolean;
      username: string;
      senha_gerada: string;
      keycloak_provisioned: boolean;
    }>("POST", `/api/v1/companies/${storeId}/users`, { body });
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
    answerQuestions?: boolean;
    useAnswerSuggestion?: boolean;
    connectMercadoLivre?: boolean;
    useBarcodeLookup?: boolean;
    useCatalogDispute?: boolean;
    useAiPhoto?: boolean;
  }) => {
    const { storeId, username, ...body } = args;
    return rest<{ ok: boolean }>(
      "PATCH",
      `/api/v1/companies/${storeId}/users/${encodeURIComponent(username)}/permissions`,
      { body },
    );
  },
  createCredentialRequest: (args: {
    storeId: string;
    kind: string;
    newUsername?: string | null;
  }) =>
    rest<{ ok: boolean; id: number }>("POST", "/api/v1/credentials/requests", {
      body: args,
    }),
  listCredentialRequests: () =>
    rest<{ requests: CredentialRequest[] }>(
      "GET",
      "/api/v1/credentials/requests",
    ),
  resolveCredentialRequest: (args: { id: number; approve: boolean }) =>
    rest<{ ok: boolean; nova_senha: string | null }>(
      "POST",
      `/api/v1/credentials/requests/${args.id}/resolve`,
      { body: { approve: args.approve } },
    ),

  // ── Configurações ───────────────────────────────────────────────────────
  getSettings: (args: { storeId?: string }) =>
    rest<{ settings: AppSettings }>("GET", "/api/v1/settings", {
      query: { storeId: args.storeId },
    }),
  updateSettings: (args: {
    cadastroStartField?: string;
    appearance?: string;
    pageSize?: number;
    pricePageSize?: number;
    reportPageSize?: number;
    republishPageSize?: number;
    catalogPageSize?: number;
    salesFeePercent?: number;
    adTemplateEnabled?: boolean;
    adTemplateHtml?: string | null;
    storeId?: string;
    photoLimitPerAd?: number;
    photoLimitMax?: number;
    aiConfidenceThreshold?: number;
    mlRequestsPerSecondPerCompany?: number | null;
    mlMaxConcurrentPerCompany?: number | null;
    mlMaxConcurrentRequests?: number | null;
    mlRequestsPerSecondOverride?: number | null;
    mlMaxConcurrentOverride?: number | null;
  }) =>
    rest<{
      ok: boolean;
      template_changed: boolean;
      template_version: number;
    }>("PUT", "/api/v1/settings", { body: args }),

  // ── Sistema / integração ────────────────────────────────────────────────
  getIntegration: () => rest<Integration>("GET", "/api/v1/system/integration"),
  getSystemStatus: () => rest<SystemStatus>("GET", "/api/v1/system/status"),

  // ── Preços e catálogo ───────────────────────────────────────────────────
  lookupByCode: (args: { mode: string; code: string; storeId?: string }) =>
    rest<{ found: boolean; product: LookupProduct | null }>(
      "GET",
      "/api/v1/catalog/lookup",
      { query: { mode: args.mode, code: args.code, storeId: args.storeId } },
    ),
  seedPriceCatalog: (args: { storeId: string }) =>
    rest<{ added: number; assigned: number; total: number }>(
      "POST",
      "/api/v1/prices/catalog/seed",
      { body: { storeId: args.storeId } },
    ),
  getPriceAnalysis: (args: { storeId: string }) =>
    rest<PriceAnalysisResponse>("GET", "/api/v1/prices/analysis", {
      query: { storeId: args.storeId },
    }),
  getPriceQueues: (args: { storeId: string }) =>
    rest<PriceQueuesResponse>("GET", "/api/v1/prices/queues", {
      query: { storeId: args.storeId },
    }),
  searchCatalogSheets: (args: {
    storeId: string;
    q: string;
    offset: number;
    limit: number;
  }) =>
    rest<CatalogSheetSearchResponse>("GET", "/api/v1/catalog/sheets", {
      query: {
        storeId: args.storeId,
        q: args.q,
        offset: args.offset,
        limit: args.limit,
      },
    }),
  listQuestions: (args: {
    storeId: string;
    status?: string;
    offset?: number;
    limit?: number;
  }) =>
    rest<QuestionsResponse>("GET", "/api/v1/questions", {
      query: {
        storeId: args.storeId,
        status: args.status,
        offset: args.offset,
        limit: args.limit,
      },
    }),
  questionHistory: (args: { storeId: string; adId: number; buyer: string }) =>
    rest<{ questions: BuyerQuestion[] }>("GET", "/api/v1/questions/history", {
      query: { storeId: args.storeId, adId: args.adId, buyer: args.buyer },
    }),
  answerQuestion: (args: {
    id: number;
    companyId: string;
    answerText: string;
    source: string;
  }) => {
    const { id, ...body } = args;
    return rest<BuyerQuestion>("POST", `/api/v1/questions/${id}/answer`, {
      body,
    });
  },
  suggestAnswer: (args: { id: number; storeId: string }) =>
    rest<AnswerSuggestion>("POST", `/api/v1/questions/${args.id}/suggestion`, {
      query: { storeId: args.storeId },
      body: {},
    }),
  getPreference: (args: { storeId: string; key: string }) =>
    rest<{ key: string; value: string }>(
      "GET",
      `/api/v1/preferences/${encodeURIComponent(args.key)}`,
      { query: { storeId: args.storeId } },
    ),
  setPreference: (args: { storeId: string; key: string; value: string }) =>
    rest<{ key: string; value: string }>(
      "PUT",
      `/api/v1/preferences/${encodeURIComponent(args.key)}`,
      { query: { storeId: args.storeId }, body: { key: args.key, value: args.value } },
    ),
  applyPriceCorrections: (args: {
    corrections: Array<{ id: number; price: number }>;
  }) =>
    rest<{
      results: Array<{ id: number; ml_updated: boolean; message: string }>;
    }>("POST", "/api/v1/prices/corrections", { body: args }),

  // ── Conexão com o Mercado Livre ─────────────────────────────────────────
  getMlConnection: (args: { storeId: string }) =>
    rest<MlConnectionStatus>("GET", "/api/v1/ml/connection", {
      query: { storeId: args.storeId },
    }),
  startMlConnection: (args: { storeId: string }) =>
    rest<{ authorization_url: string }>("POST", "/api/v1/ml/connection/start", {
      query: { storeId: args.storeId },
      body: {},
    }),
  disconnectMl: (args: { storeId: string }) =>
    rest<MlConnectionStatus>("POST", "/api/v1/ml/connection/disconnect", {
      query: { storeId: args.storeId },
      body: {},
    }),
  importMlAds: (args: { storeId: string }) =>
    rest<MlImportStatus>("POST", "/api/v1/ml/connection/import", {
      query: { storeId: args.storeId },
      body: {},
    }),

  // ── IA de catalogação ───────────────────────────────────────────────────
  identify: (args: {
    fotoKey?: string | null;
    sku?: string | null;
    storeId?: string;
  }) =>
    rest<{
      titulo: string;
      confianca: number;
      precisa_segunda_opiniao: boolean;
      part_number: string | null;
      oem: string | null;
      observacao: string;
    }>("POST", "/api/v1/ai/identify", { body: args }),
};
