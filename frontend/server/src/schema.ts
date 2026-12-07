// ─────────────────────────────────────────────────────────────────────────────
// schema.ts — as tabelas do mock, sem banco de dados.
//
// Antes isto era um schema Drizzle/SQLite. Não precisa mais: o servidor
// mock guarda tudo direto no JSON (`data/mock.json`), então este
// arquivo só declara, para cada tabela, os campos, os valores padrão
// de um insert e se o `id` é automático — usando as tabelinhas de
// json-db.ts. Os NOMES e os TIPOS continuam os mesmos de antes, para
// as actions (e os tipos que o front importa delas) não mudarem.
//
// Para adicionar um campo: acrescente na interface da linha, na lista
// de chaves do createTable e no documento JSON (mock-json.ts monta e
// lê o arquivo). Não há migração SQL nenhuma para escrever.
// ─────────────────────────────────────────────────────────────────────────────

import { createTable } from "./json-db";

// Funnel stages an ad moves through, from photo capture to published.
// `finalizado` is the terminal stage (sold / ended).
export const AD_STAGES = [
  "fotos",
  "cadastro",
  "revisao",
  "publicado",
  "pausado",
  "finalizado",
] as const;

export type AdStage = (typeof AD_STAGES)[number];

export const BANNER_THEMES = ["preto", "amarelo", "branco"] as const;
export type BannerTheme = (typeof BANNER_THEMES)[number];

export const BANNER_LOGOS = ["exemplo", "personalizado", "sem-logo"] as const;
export type BannerLogo = (typeof BANNER_LOGOS)[number];

// Where the cursor starts when the cadastro (registration) page opens for a
// new ad: the photo picker, the barcode field, or the SKU field. Configurable
// on the settings page.
export const CADASTRO_START_FIELDS = ["fotos", "codigo_barras", "sku"] as const;
export type CadastroStartField = (typeof CADASTRO_START_FIELDS)[number];

// Admin appearance chosen on the settings page: "branco" is the clean light
// mode, "preto" is the dark mode. It overrides the system preference.
export const APPEARANCE_MODES = ["branco", "preto"] as const;
export type AppearanceMode = (typeof APPEARANCE_MODES)[number];

// How many cards the painel list brings PER PAGE: the list of cards
// IS the publications list (there is no separate recent-publications
// function), and the front asks the backend for ONE page at a time
// (offset + limit), never the whole list. Chosen by the store's super
// user in Configurações — the single pagination config.
export const PAGE_SIZES = [10, 20, 50] as const;
export type PageSize = (typeof PAGE_SIZES)[number];
// The price-analysis list's OWN page sizes — a separate setting from
// the cards list's (the two are edited together in "Paginações").
export const PRICE_PAGE_SIZES = [5, 10, 15] as const;
export type PricePageSize = (typeof PRICE_PAGE_SIZES)[number];

const now = (): Date => new Date();

// ── app_settings (linha única, id = 1) ──────────────────────────────────────
// Guarda, entre outras coisas, o interruptor do mock (o `isMockEnabled`
// da exportação) e os endpoints — ver os comentários dos campos na
// interface. No JSON ela é a seção `configuracoes`.
export interface AppSettingsRow {
  id: number;
  cadastroStartField: CadastroStartField;
  appearance: AppearanceMode;
  // Visual identity applied to every ad: ONE single HTML model with a
  // {{descricao}} placeholder — frete, envio, garantia, pagamento and
  // devoluções are written inside the HTML itself, not in separate fields.
  adTemplateEnabled: boolean;
  adTemplateHtml: string | null;
  // Version of the visual-identity HTML model: bumped by updateSettings
  // on every save that touches the identity (HTML or the on/off switch).
  // Whether a save really changed it is validated by the BACKEND, which
  // answers in updateSettings' template_changed flag.
  adTemplateVersion: number;
  // Legacy separate-block fields of the identity — no longer read.
  adTemplateFrete: string | null;
  adTemplateEnvio: string | null;
  adTemplateGarantia: string | null;
  adTemplatePagamento: string | null;
  // Percentage charged over each sale (marketplace fee) used by the
  // Relatórios sales report. Editing is admin-only or per-user released.
  salesFeePercent: number;
  pageSize: number;
  pricePageSize: number;
  // The reports list's OWN page size — a third separate setting,
  // edited in the same "Paginações" section: 10, 20 or 50 items per
  // page, like the cards list. The reports list (and its pagination
  // setting) only exists for whoever holds the view_reports release.
  reportPageSize: number;
  // The bulk-republish queue's OWN page size — a fourth separate
  // setting, edited in the same "Paginações" section: 10, 20 or 50
  // items per page, like the cards and reports lists. The queue is
  // worked little by little — one page at a time — so its size is
  // also the batch size of each republication round. The queue (and
  // its pagination setting) only exists for whoever holds the
  // edit_identity release, which the republish function rides on.
  republishPageSize: number;
  // ENVIRONMENT config: mockEnabled ON (default) = everything runs on
  // the built-in mock; OFF = the system expects the real backend at
  // apiEndpoint, spoken to with Bearer + antiforgery. Only the platform
  // admin changes these, on the Integração screen. The front-end only
  // READS this config — every validation stays on the server.
  mockEnabled: boolean;
  apiEndpoint: string | null;
  // The MOCK's own base URL (a fictitious endpoint, normally localhost).
  // Null falls back to DEFAULT_MOCK_ENDPOINT in mock-json.ts.
  mockEndpoint: string | null;
  // LEGACY global function limits — per store now (stores table).
  photoLimitPerAd: number;
  aiConfidenceThreshold: number;
  updatedAt: Date;
}

export const appSettings = createTable<AppSettingsRow, Partial<AppSettingsRow>>(
  "app_settings",
  [
    "id", "cadastroStartField", "appearance", "adTemplateEnabled",
    "adTemplateHtml", "adTemplateVersion", "adTemplateFrete",
    "adTemplateEnvio", "adTemplateGarantia", "adTemplatePagamento",
    "salesFeePercent", "pageSize", "pricePageSize", "reportPageSize",
    "republishPageSize",
    "mockEnabled", "apiEndpoint", "mockEndpoint", "photoLimitPerAd",
    "aiConfidenceThreshold", "updatedAt",
  ],
  {
    defaults: {
      cadastroStartField: "fotos",
      appearance: "branco",
      adTemplateEnabled: true,
      adTemplateHtml: null,
      adTemplateVersion: 1,
      adTemplateFrete: null,
      adTemplateEnvio: null,
      adTemplateGarantia: null,
      adTemplatePagamento: null,
      salesFeePercent: 17,
      pageSize: 10,
      pricePageSize: 10,
      reportPageSize: 10,
      republishPageSize: 10,
      mockEnabled: true,
      apiEndpoint: null,
      mockEndpoint: null,
      photoLimitPerAd: 50,
      aiConfidenceThreshold: 0.65,
      updatedAt: now,
    },
  },
);

// ── stores ──────────────────────────────────────────────────────────────────
// The platform's stores (clients). Each store has its own banner (name,
// tagline, theme, logo), its own ads and its own users — and exactly ONE
// super user of control (managerUsername): the single person who makes
// the releases in that store. União's manager is otavio; Istranhu's is
// douglas. The platform admin ("admin") manages no store himself.
// Rows are seeded lazily by seedPlatform; a missing row falls back to
// the built-in STORE_DEFAULTS in actions.ts. No JSON: seção `lojas`.
export interface StoreRow {
  id: string;
  name: string;
  tagline: string;
  theme: BannerTheme;
  logo: BannerLogo;
  customLogoKey: string | null;
  managerUsername: string;
  // The super user's registration e-mail, recorded by the platform
  // admin when he registers the store's super user. Null while the
  // super user has no registration.
  managerEmail: string | null;
  // The platform admin can disable a store's super user (he keeps his
  // common-user access, but makes no releases until re-enabled).
  managerDisabled: boolean;
  // Administrative switch of the whole store: an inactive store cannot
  // be entered by anyone until the admin reactivates it.
  active: boolean;
  inactiveReason: string | null;
  // Function limits OF THIS STORE (photos per ad, vision-AI confidence).
  photoLimitPerAd: number;
  // The CEILING the platform admin sets for this store's photo count
  // (2 to 50): the super user may configure photoLimitPerAd DOWN from
  // there, never above it.
  photoLimitMax: number;
  aiConfidenceThreshold: number;
  updatedAt: Date;
}

export const stores = createTable<StoreRow, Partial<StoreRow>>(
  "stores",
  [
    "id", "name", "tagline", "theme", "logo", "customLogoKey",
    "managerUsername", "managerEmail", "managerDisabled", "active",
    "inactiveReason", "photoLimitPerAd", "photoLimitMax",
    "aiConfidenceThreshold", "updatedAt",
  ],
  {
    defaults: {
      theme: "preto",
      logo: "exemplo",
      customLogoKey: null,
      managerEmail: null,
      managerDisabled: false,
      active: true,
      inactiveReason: null,
      photoLimitPerAd: 50,
      photoLimitMax: 50,
      aiConfidenceThreshold: 0.65,
      updatedAt: now,
    },
  },
);

// ── banner_settings (LEGACY) ────────────────────────────────────────────────
// Single-row store banner of the single-store version. Superseded by
// the per-store banner on the stores table; kept only so old references
// keep compiling. Nothing reads or writes it.
export interface BannerSettingsRow {
  id: number;
  storeName: string;
  tagline: string;
  theme: BannerTheme;
  logo: BannerLogo;
  customLogoKey: string | null;
  updatedAt: Date;
}

export const bannerSettings = createTable<
  BannerSettingsRow,
  Partial<BannerSettingsRow>
>(
  "banner_settings",
  ["id", "storeName", "tagline", "theme", "logo", "customLogoKey", "updatedAt"],
  {
    defaults: {
      storeName: "União Auto Peças",
      tagline: "Painel de anúncios · Mercado Livre",
      theme: "preto",
      logo: "exemplo",
      customLogoKey: null,
      updatedAt: now,
    },
  },
);

// ── user_permissions ────────────────────────────────────────────────────────
// Per-user permissions for the common (non-admin) users, released one
// by one: each user has their own row, keyed by (storeId, username).
// Users belong to exactly ONE store — usernames are unique across the
// whole tool. The admin has no row — the admin can do everything.
// A missing row falls back to the per-user defaults served by
// getUserPermissions. No JSON: seção `usuarios` (com as flags).
export interface UserPermissionsRow {
  storeId: string;
  username: string;
  // REQUIRED in every registration flow. Null only on legacy rows.
  email: string | null;
  createAds: boolean;
  publishAds: boolean;
  changePrice: boolean;
  editIdentity: boolean;
  // The store banner is also a releasable function.
  editBanner: boolean;
  // Editing the sales-fee percentage of the Relatórios sales report.
  editMargin: boolean;
  // Changing how many photos an ad may carry (down from the ceiling).
  editPhotoLimit: boolean;
  // Changing the vision-AI accuracy index.
  editAiThreshold: boolean;
  // Seeing the price-validation entry (Análise de preços).
  validatePrice: boolean;
  // Seeing the Relatórios screen at all: unlike the ads (which every
  // user of the store sees), the reports are a RELEASED function —
  // the Relatórios button and page only appear for whoever holds
  // this release (the store's super users hold it by default), and
  // the reports pagination setting in Configurações follows it.
  viewReports: boolean;
  updatedAt: Date;
}

export const userPermissions = createTable<
  UserPermissionsRow,
  Partial<UserPermissionsRow>
>(
  "user_permissions",
  [
    "storeId", "username", "email", "createAds", "publishAds",
    "changePrice", "editIdentity", "editBanner", "editMargin",
    "editPhotoLimit", "editAiThreshold", "validatePrice", "viewReports", "updatedAt",
  ],
  {
    defaults: {
      storeId: "uniao",
      email: null,
      createAds: false,
      publishAds: false,
      changePrice: false,
      editIdentity: false,
      editBanner: false,
      editMargin: false,
      editPhotoLimit: false,
      editAiThreshold: false,
      validatePrice: false,
      viewReports: false,
      updatedAt: now,
    },
  },
);

// ── credential_requests ─────────────────────────────────────────────────────
// Credential-change requests for a store's super user, opened by the
// platform admin and decided by the super user himself. Approving a
// "senha" request does NOT set a password — a NEW password is generated
// (3 characters in the mock) and shown once on screen; nothing is sent
// by e-mail. No JSON: seção `solicitacoes_credencial`.
export interface CredentialRequestRow {
  id: number;
  storeId: string;
  username: string;
  kind: "senha" | "login";
  newUsername: string | null;
  status: "aguardando_aprovacao" | "concluida" | "recusada";
  createdAt: Date;
  resolvedAt: Date | null;
}

export const credentialRequests = createTable<
  CredentialRequestRow,
  Partial<CredentialRequestRow>
>(
  "credential_requests",
  [
    "id", "storeId", "username", "kind", "newUsername", "status",
    "createdAt", "resolvedAt",
  ],
  {
    autoId: true,
    defaults: {
      newUsername: null,
      status: "aguardando_aprovacao",
      createdAt: now,
      resolvedAt: null,
    },
  },
);

// ── user_credentials ────────────────────────────────────────────────────────
// Per-user CREDENTIALS: one row per person who can log in — the
// platform admin (storeId null, role "admin") and every store user
// (role "comum"). Only the password HASH lives here — never the
// password itself. The login validates against this hash, and
// generating a new password rewrites THIS row's hash. No JSON: seção
// `credenciais`, então o arquivo de salvamento carrega os hashes.
export interface UserCredentialRow {
  username: string;
  storeId: string | null;
  role: "admin" | "comum";
  passwordHash: string;
  updatedAt: Date;
}

export const userCredentials = createTable<
  UserCredentialRow,
  Partial<UserCredentialRow>
>(
  "user_credentials",
  ["username", "storeId", "role", "passwordHash", "updatedAt"],
  {
    defaults: { storeId: null, role: "comum", updatedAt: now },
  },
);

// ── mock_documents (virtual, sem uso) ───────────────────────────────────────
// Antes o documento JSON do mock era guardado numa linha desta tabela
// DENTRO do SQLite — era o banco guardando o arquivo que devia
// substituí-lo. Acabou: o documento agora é só o arquivo
// `data/mock.json` no disco (mock-json.ts o monta e o servidor o
// grava). A declaração fica só para compatibilidade de tipos.
export interface MockDocumentRow {
  id: number;
  content: string;
  updatedAt: Date;
}

export const mockDocuments = createTable<
  MockDocumentRow,
  Partial<MockDocumentRow>
>(
  "mock_documents",
  ["id", "content", "updatedAt"],
  { defaults: { content: "", updatedAt: now } },
);

// ── ads ─────────────────────────────────────────────────────────────────────
// No JSON: seção `anuncios`. Cada anúncio pertence a UMA loja
// (storeId); o painel de uma loja só vê os dela.
export interface AdRow {
  storeId: string;
  id: number;
  title: string;
  // Example photo bundled with the app (key into the client's photo
  // map); null renders the clean imageless state.
  photoKey: string | null;
  price: number | null;
  stock: number | null;
  sku: string | null;
  // EAN / barcode typed or scanned on the cadastro page.
  barcode: string | null;
  // Part number and OEM code — researched in the photo flow, or
  // returned directly by the code lookup in the SKU / barcode flows.
  partNumber: string | null;
  oemCode: string | null;
  mlId: string | null;
  stage: AdStage;
  notes: string | null;
  // The visual-identity HTML version/switch this ad was published
  // with (stamped when the ad enters Publicado; null = legacy, read
  // as version 1 with the HTML enabled). listAds compares both stamps
  // against the current identity and answers template_outdated.
  templateVersion: number | null;
  templateEnabled: boolean | null;
  // When this ad was last REPUBLISHED with the then-current visual
  // identity by the bulk-republish function (republishAdsWithNewIdentity
  // in actions.ts): the record that the republication happened — the
  // ad's stamps move to the current version/switch state and this
  // timestamp stays as the proof, shown on the card. Null on ads
  // never republished that way.
  templateRepublishedAt: Date | null;
  // Price-analysis reference: the market median found for this ad.
  marketPrice: number | null;
  // Result of the last simulated sync of a price correction to the
  // Mercado Livre publication: "sincronizado" or "falhou".
  mlSyncStatus: "sincronizado" | "falhou" | null;
  mlSyncMessage: string | null;
  createdAt: Date;
  updatedAt: Date;
}

export const ads = createTable<AdRow, Partial<AdRow>>(
  "ads",
  [
    "storeId", "id", "title", "photoKey", "price", "stock", "sku",
    "barcode", "partNumber", "oemCode", "mlId", "stage", "notes",
    "templateVersion", "templateEnabled", "templateRepublishedAt",
    "marketPrice", "mlSyncStatus",
    "mlSyncMessage", "createdAt", "updatedAt",
  ],
  {
    autoId: true,
    defaults: {
      storeId: "uniao",
      photoKey: null,
      price: null,
      stock: null,
      sku: null,
      barcode: null,
      partNumber: null,
      oemCode: null,
      mlId: null,
      stage: "fotos",
      notes: null,
      templateVersion: null,
      templateEnabled: null,
      templateRepublishedAt: null,
      marketPrice: null,
      mlSyncStatus: null,
      mlSyncMessage: null,
      createdAt: now,
      updatedAt: now,
    },
  },
);
