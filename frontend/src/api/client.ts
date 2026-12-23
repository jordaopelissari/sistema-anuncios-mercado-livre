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
  MercadoLivreTestUser,
  MercadoLivreTestUserBalance,
  SessionStatus,
  AnswerSuggestion,
  BuyerQuestion,
  CatalogSheetSearchResponse,
  PriceAnalysisResponse,
  PriceQueuesResponse,
  QuestionsResponse,
  PostSaleConversationDetail,
  PostSaleConversationsResponse,
  PostSaleMessage,
  DispatchTodayResponse,
  SalesStatusResponse,
  ReportResponse,
  RepublishResponse,
  PaymentCheckout,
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

  getMe: () => rest<Me>("GET", "/api/v1/auth/me"),
  getSession: () =>
    rest<SessionStatus>("GET", "/api/v1/auth/session", { public: true }),
  consumeManagerAccessLink: (args: { token: string }) =>
    rest<{ company_id: string; username: string; email: string }>(
      "POST",
      "/api/v1/auth/access-link",
      { body: args, public: true },
    ),
  revokeSessions: (args: { username: string }) =>
    rest<{ ok: boolean }>("POST", "/api/v1/auth/sessions/revoke", {
      body: args,
    }),

  getSignupOptions: () =>
    rest<SignupOptions>("GET", "/api/v1/signup/options", { public: true }),
  verifySignupPayment: (args: { email: string; plan: string }) =>
    rest<PaymentVerification>("POST", "/api/v1/signup/payment-verification", {
      body: args,
      public: true,
    }),
  createSignupPaymentCheckout: (args: {
    email: string;
    plan: string;
    turnstileToken?: string;
  }) =>
    rest<PaymentCheckout>("POST", "/api/v1/signup/payment-checkout", {
      body: args,
      public: true,
    }),
  signup: (args: {
    companyName: string;
    ownerName: string;
    email: string;
    plan: string;
    connectionMethod: string;
    secondFactor: "none" | "totp";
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
    secondFactor: "none" | "totp";
  }) => {
    const { storeId, username, ...body } = args;
    return rest<{ ok: boolean }>(
      "PATCH",
      `/api/v1/companies/${storeId}/users/${encodeURIComponent(username)}/connection`,
      { body },
    );
  },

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
        store_id: args.storeId,
        offset: args.offset,
        limit: args.limit,
        stage: args.stage,
        search: args.search,
        sort: args.sort,
      },
    }),
  getAd: (args: { id: string }) =>
    rest<import("./types").Ad>("GET", `/api/v1/ads/${args.id}`),
  createAd: (args: AdUpsertArgs & { storeId: string }) =>
    rest<{ id: string }>("POST", "/api/v1/ads", {
      body: { ...args, store_id: args.storeId },
    }),
  updateAd: (args: AdUpsertArgs & { id: string }) => {
    const { id, ...body } = args;
    return rest<{ ok: boolean }>("PUT", `/api/v1/ads/${id}`, { body });
  },
  setAdStage: (args: { id: string; stage: string }) =>
    rest<{ ok: boolean }>("PATCH", `/api/v1/ads/${args.id}/stage`, {
      body: { stage: args.stage },
    }),
  deleteAd: (args: { id: string }) =>
    rest<{ ok: boolean }>("DELETE", `/api/v1/ads/${args.id}`),
  seedExampleAds: (args: { storeId: string }) =>
    rest<{ seeded: number }>("POST", "/api/v1/ads/seed-example", {
      body: { store_id: args.storeId },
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

  getReportAds: (args: {
    storeId: string;
    report: string;
    offset: number;
    limit: number;
    sort?: string;
  }) =>
    rest<ReportResponse>("GET", "/api/v1/reports", {
      query: {
        store_id: args.storeId,
        report: args.report,
        offset: args.offset,
        limit: args.limit,
        sort: args.sort,
      },
    }),
  getDispatchToday: (args: { storeId: string }) =>
    rest<DispatchTodayResponse>(
      "GET",
      "/api/v1/reports/dispatch-today",
      { query: { store_id: args.storeId } },
    ),
  getSalesStatus: (args: { storeId: string; days?: number }) =>
    rest<SalesStatusResponse>("GET", "/api/v1/reports/sales-status", {
      query: { store_id: args.storeId, days: args.days ?? 30 },
    }),
  getRepublishQueue: (args: {
    storeId: string;
    offset: number;
    limit: number;
    sort?: string;
  }) =>
    rest<ReportResponse>("GET", "/api/v1/republish/queue", {
      query: {
        store_id: args.storeId,
        offset: args.offset,
        limit: args.limit,
        sort: args.sort,
      },
    }),
  getRepublishCount: (args: { storeId: string }) =>
    rest<{ count: number }>("GET", "/api/v1/republish/count", {
      query: { store_id: args.storeId },
    }),
  republishAdsWithNewIdentity: (args: { storeId: string; ids: string[] }) =>
    rest<RepublishResponse>("POST", "/api/v1/republish", {
      body: { ...args, store_id: args.storeId },
    }),

  getStores: () => rest<{ stores: Store[] }>("GET", "/api/v1/companies"),
  createStore: (args: {
    companyName: string;
    ownerName: string;
    email: string;
    plan: string;
    temporaryPassword?: string;
  }) =>
    rest<{
      ok: boolean;
      company_id: string;
      company_name: string;
      username: string;
      email: string;
      plan: string;
      senha_gerada: string;
      keycloak_provisioned: boolean;
    }>("POST", "/api/v1/companies", { body: args }),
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
  uploadPhoto: (args: { dataBase64: string; mimeType: string }) =>
    rest<{ key: string }>("POST", "/api/v1/files", { body: args }),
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
  resetStoreManagerPassword: (args: { storeId: string }) =>
    rest<{
      ok: boolean;
      username: string;
      senha_gerada: string;
      keycloak_provisioned: boolean;
    }>("POST", `/api/v1/companies/${args.storeId}/manager/reset-password`),
  createStoreManagerAccessLink: (args: { storeId: string }) =>
    rest<{
      ok: boolean;
      username: string;
      link_token: string;
      expires_at: string;
    }>("POST", `/api/v1/companies/${args.storeId}/manager/access-link`),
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
    removeMercadoLivreLink?: boolean;
  }) => {
    const { storeId, removeMercadoLivreLink, ...restBody } = args;
    return rest<{ ok: boolean; ml_link_removed: boolean }>(
      "PATCH",
      `/api/v1/companies/${storeId}/active`,
      {
        body: {
          ...restBody,
          remove_mercado_livre_link:
            removeMercadoLivreLink ?? false,
        },
      },
    );
  },
  setStoreManagerDisabled: (args: { storeId: string; disabled: boolean }) => {
    const { storeId, ...body } = args;
    return rest<{ ok: boolean }>(
      "PATCH",
      `/api/v1/companies/${storeId}/manager/access`,
      { body },
    );
  },

  getUserPermissions: (args: { storeId: string }) =>
    rest<UserPermissionsResponse>(
      "GET",
      `/api/v1/companies/${args.storeId}/users`,
    ),
  createUser: (args: { storeId: string; username: string; email: string; connectionMethod: string }) => {
    const { storeId, ...body } = args;
    return rest<{
      ok: boolean;
      username: string;
      senha_gerada: string;
      keycloak_provisioned: boolean;
      connection_method: string;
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
    rest<{ ok: boolean; id: string }>("POST", "/api/v1/credentials/requests", {
      body: { ...args, store_id: args.storeId },
    }),
  listCredentialRequests: () =>
    rest<{ requests: CredentialRequest[] }>(
      "GET",
      "/api/v1/credentials/requests",
    ),
  resolveCredentialRequest: (args: { id: string; approve: boolean }) =>
    rest<{ ok: boolean; nova_senha: string | null }>(
      "POST",
      `/api/v1/credentials/requests/${args.id}/resolve`,
      { body: { approve: args.approve } },
    ),

  getSettings: (args: { storeId?: string }) =>
    rest<{ settings: AppSettings }>("GET", "/api/v1/settings", {
      query: { store_id: args.storeId },
    }),
  updateSettings: (args: {
    registrationStartField?: string;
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
    }>("PUT", "/api/v1/settings", {
      body: { ...args, store_id: args.storeId },
    }),

  getIntegration: () => rest<Integration>("GET", "/api/v1/system/integration"),
  getSystemStatus: () => rest<SystemStatus>("GET", "/api/v1/system/status"),
  getOutbox: () =>
    rest<import("./types").OutboxCommandStatus[]>(
      "GET",
      "/api/v1/system/outbox",
    ),
  createMercadoLivreTestUser: (role: "seller" | "buyer") =>
    rest<MercadoLivreTestUser>(
      "POST",
      `/api/v1/system/mercado-livre/test-users/${role}`,
      { body: {} },
    ),

  addMercadoLivreTestUserBalance: (args: {
    userId: string;
    amount: number;
  }) =>
    rest<MercadoLivreTestUserBalance>(
      "POST",
      "/api/v1/system/mercado-livre/test-users/balance",
      { body: { user_id: args.userId, amount: args.amount } },
    ),

  lookupByCode: (args: { mode: string; code: string; storeId?: string }) =>
    rest<{ found: boolean; product: LookupProduct | null }>(
      "GET",
      "/api/v1/catalog/lookup",
      { query: { mode: args.mode, code: args.code, store_id: args.storeId } },
    ),
  seedPriceCatalog: (args: { storeId: string }) =>
    rest<{ added: number; assigned: number; total: number }>(
      "POST",
      "/api/v1/prices/catalog/seed",
      { body: { store_id: args.storeId } },
    ),
  getPriceAnalysis: (args: { storeId: string }) =>
    rest<PriceAnalysisResponse>("GET", "/api/v1/prices/analysis", {
      query: { store_id: args.storeId },
    }),
  getPriceQueues: (args: { storeId: string }) =>
    rest<PriceQueuesResponse>("GET", "/api/v1/prices/queues", {
      query: { store_id: args.storeId },
    }),
  searchCatalogSheets: (args: {
    storeId: string;
    q: string;
    offset: number;
    limit: number;
  }) =>
    rest<CatalogSheetSearchResponse>("GET", "/api/v1/catalog/sheets", {
      query: {
        store_id: args.storeId,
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
        store_id: args.storeId,
        status: args.status,
        offset: args.offset,
        limit: args.limit,
      },
    }),
  questionHistory: (args: { storeId: string; adId: string; buyer: string }) =>
    rest<{ questions: BuyerQuestion[] }>("GET", "/api/v1/questions/history", {
      query: { store_id: args.storeId, adId: args.adId, buyer: args.buyer },
    }),
  answerQuestion: (args: {
    id: string;
    companyId: string;
    answerText: string;
    source: string;
  }) => {
    const { id, ...body } = args;
    return rest<BuyerQuestion>("POST", `/api/v1/questions/${id}/answer`, {
      body,
    });
  },
  suggestAnswer: (args: { id: string; storeId: string }) =>
    rest<AnswerSuggestion>("POST", `/api/v1/questions/${args.id}/suggestion`, {
      query: { store_id: args.storeId },
      body: {},
    }),
  listPostSaleConversations: (args: {
    storeId: string;
    search?: string;
    filter?: string;
    offset?: number;
    limit?: number;
  }) =>
    rest<PostSaleConversationsResponse>(
      "GET",
      "/api/v1/post-sale/conversations",
      {
        query: {
          store_id: args.storeId,
          search: args.search,
          filter: args.filter,
          offset: args.offset,
          limit: args.limit,
        },
      },
    ),
  getPostSaleConversation: (args: { id: string; storeId: string }) =>
    rest<PostSaleConversationDetail>(
      "GET",
      `/api/v1/post-sale/conversations/${args.id}`,
      { query: { store_id: args.storeId } },
    ),
  refreshPostSaleConversation: (args: { id: string; storeId: string }) =>
    rest<PostSaleConversationDetail>(
      "POST",
      `/api/v1/post-sale/conversations/${args.id}/refresh`,
      { query: { store_id: args.storeId }, body: {} },
    ),
  sendPostSaleMessage: (args: {
    id: string;
    companyId: string;
    text: string;
  }) => {
    const { id, ...body } = args;
    return rest<PostSaleMessage>(
      "POST",
      `/api/v1/post-sale/conversations/${id}/messages`,
      { body },
    );
  },
  retryPostSaleMessage: (args: { id: string; storeId: string }) =>
    rest<PostSaleMessage>(
      "POST",
      `/api/v1/post-sale/messages/${args.id}/retry`,
      { query: { store_id: args.storeId }, body: {} },
    ),
  getPreference: (args: { storeId: string; key: string }) =>
    rest<{ key: string; value: string }>(
      "GET",
      `/api/v1/preferences/${encodeURIComponent(args.key)}`,
      { query: { store_id: args.storeId } },
    ),
  setPreference: (args: { storeId: string; key: string; value: string }) =>
    rest<{ key: string; value: string }>(
      "PUT",
      `/api/v1/preferences/${encodeURIComponent(args.key)}`,
      { query: { store_id: args.storeId }, body: { key: args.key, value: args.value } },
    ),
  applyPriceCorrections: (args: {
    corrections: Array<{ id: string; price: number }>;
  }) =>
    rest<{
      results: Array<{ id: string; ml_updated: boolean; message: string }>;
    }>("POST", "/api/v1/prices/corrections", { body: args }),

  getMlConnection: (args: { storeId: string }) =>
    rest<MlConnectionStatus>("GET", "/api/v1/ml/connection", {
      query: { store_id: args.storeId },
    }),
  startMlConnection: (args: { storeId: string }) =>
    rest<{ authorization_url: string }>("POST", "/api/v1/ml/connection/start", {
      query: { store_id: args.storeId },
      body: {},
    }),
  disconnectMl: (args: { storeId: string }) =>
    rest<MlConnectionStatus>("POST", "/api/v1/ml/connection/disconnect", {
      query: { store_id: args.storeId },
      body: {},
    }),
  importMlAds: (args: { storeId: string }) =>
    rest<MlImportStatus>("POST", "/api/v1/ml/connection/import", {
      query: { store_id: args.storeId },
      body: {},
    }),
  syncMlAds: (args: { storeId: string }) =>
    rest<MlImportStatus>("POST", "/api/v1/ml/connection/sync", {
      query: { store_id: args.storeId },
      body: {},
    }),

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
    }>("POST", "/api/v1/ai/identify", {
      body: { ...args, store_id: args.storeId },
    }),
};
