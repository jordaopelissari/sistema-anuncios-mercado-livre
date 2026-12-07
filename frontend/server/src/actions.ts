// Actions for this artifact. One file, one exported `Actions` map.
//
// Each action has a zod Request/Response schema, a one-sentence
// `description` for the user's agent, and a handler. The handler
// receives a typed `ctx` (see `@hatch/space-sdk`) with:
//   ctx.db<typeof schema>()  — o banco JSON (json-db.ts): tabelas em memória,
//                             persistidas direto no arquivo data/mock.json
//   ctx.tool                 — direct calls: web search, search verticals,
//                             generate_media, saved_product_lists (see `SpaceToolClient`)
//   ctx.agent.spawnTask      — background agent task for reading full pages,
//                             multi-step browsing, or agent-only tools;
//                             results arrive through `expectsAction`
//   ctx.inference            — direct model-only inference for bounded
//                             transformations: extraction, classification,
//                             summarization, formatting, JSON generation
//   ctx.blobs                — placeholder blob storage API for action-owned
//                             binary data (put/getUrl/delete/head/list)
//   ctx.emit                 — streaming responses (defineStreamingAction only)
//   ctx.invalidateQueries    — notify all clients to refetch data after writes
//
// `satisfies ActionsModule` enforces that every value in `Actions` is a real
// action (not a stray helper) without widening the type — call-site typing
// on the client stays precise per-action.
//
// The client picks up types from this file via
// `import type { Actions } from "../../server/src/actions"`.

import {
defineAction,
z,
type ActionsModule,
type Ctx,
} from "@hatch/space-sdk";
import { and, desc, eq } from "./json-db";
import * as schema from "./schema";
import {
AD_STAGES,
BANNER_LOGOS,
BANNER_THEMES,
APPEARANCE_MODES,
CADASTRO_START_FIELDS,
PAGE_SIZES,
PRICE_PAGE_SIZES,
type AdStage,
} from "./schema";

import {
  ALL_PERMISSIONS,
  BUILTIN_EMAILS,
  MAX_USERS_PER_STORE,
  NEW_USER_DEFAULTS,
  NO_PERMISSIONS,
  PERMISSION_DEFAULTS,
  STORE_BUILTIN_USERS,
  permissionColumns,
  registeredStoreUsers,
  type PermissionSet,
  type UserPermissionsRow,
} from "./permissions";

import {
  DEFAULT_AD_TEMPLATE,
  currentTemplateState,
  templateOutdated,
  type AdRow,
  type TemplateState,
} from "./template";

import {
  DEFAULT_MOCK_ENDPOINT,
  applyMockDocument,
  mockCounts,
  parseMockDocument,
  persistMockDocument,
  readStoredCatalogs,
  readStoredExtras,
  recordMockLogo,
  type MockCatalogs,
  type MockDocument,
  type MockExtras,
} from "./mock-json";

const stageEnum = z.enum(AD_STAGES);
const bannerThemeEnum = z.enum(BANNER_THEMES);
const bannerLogoEnum = z.enum(BANNER_LOGOS);
const cadastroStartFieldEnum = z.enum(CADASTRO_START_FIELDS);
const appearanceEnum = z.enum(APPEARANCE_MODES);
const pageSizeEnum = z.union([
  z.literal(10),
  z.literal(20),
  z.literal(50),
]);

// The price-analysis list's own page sizes: 5, 10 or 15 — a SEPARATE
// setting from the cards list's, edited together with it in the
// "Paginações" section of Configurações.
const pricePageSizeEnum = z.union([
  z.literal(5),
  z.literal(10),
  z.literal(15),
]);

const bannerShape = z.object({
  store_id: z.string(),
  store_name: z.string(),
  tagline: z.string(),
  theme: bannerThemeEnum,
  logo: bannerLogoEnum,
  custom_logo_url: z.string().nullable(),
});

// ── Stores ─────────────────────────────────────────────────────────────
// The platform's stores. Each store has its own banner, ads and users —
// and exactly ONE super user of control (manager_username): the single
// person who makes the releases in that store. União's manager is the
// otavio; Istranhu's is douglas. The platform admin ("admin") is NOT
// the super user of any store — he administers the stores (people and
// releases) from the Lojas screen,
// without seeing inside them. Built-in defaults below are served when a
// store has no saved row yet (seedPlatform persists them).
type StoreDef = {
  id: string;
  name: string;
  tagline: string;
  theme: (typeof BANNER_THEMES)[number];
  logo: (typeof BANNER_LOGOS)[number];
  manager_username: string;
  // The super user's registration e-mail, recorded by the platform
  // admin when he registers him — his generated password is sent to
  // this e-mail (mock in the MVP). Null while he has no registration.
  manager_email: string | null;
  manager_disabled: boolean;
  active: boolean;
  inactive_reason: string | null;
  // This store's own function limits (photos per ad, vision-AI minimum
  // score), released to its super user by the platform admin.
  photo_limit_per_ad: number;
  // The admin's ceiling for the photo count (2–50): the super user may
  // configure photo_limit_per_ad down from this value — and only with
  // the edit_photo_limit release.
  photo_limit_max: number;
  ai_confidence_threshold: number;
};

const STORE_DEFAULTS: StoreDef[] = [
  {
    id: "uniao",
    name: "União Auto Peças",
    tagline: "Painel de anúncios · Mercado Livre",
    theme: "preto",
    logo: "exemplo",
    manager_username: "otavio",
    manager_email: "otavio@asd.com",
    manager_disabled: false,
    active: true,
    inactive_reason: null,
    photo_limit_per_ad: 50,
    photo_limit_max: 50,
    ai_confidence_threshold: 0.65,
  },
  {
    id: "istranhu",
    name: "Istranhu Auto Peças",
    tagline: "Informática e tecnologia · Mercado Livre",
    theme: "preto",
    logo: "exemplo",
    manager_username: "douglas",
    manager_email: "douglas@istranhu.com",
    manager_disabled: false,
    active: true,
    inactive_reason: null,
    photo_limit_per_ad: 50,
    photo_limit_max: 50,
    ai_confidence_threshold: 0.65,
  },
  {
    // A clothing store with NO registrations at all: no users, no ads
    // and NO super user registered yet (empty manager_username, null
    // manager_email) — it exists so the platform admin's super-user
    // registration flow can be validated on a store that has none.
    id: "vestuario",
    name: "Veste Bem Modas",
    tagline: "Roupas e moda · Mercado Livre",
    theme: "preto",
    logo: "sem-logo",
    manager_username: "",
    manager_email: null,
    manager_disabled: false,
    active: true,
    inactive_reason: null,
    photo_limit_per_ad: 50,
    photo_limit_max: 50,
    ai_confidence_threshold: 0.65,
  },
];

const storeIdSchema = z.string().trim().min(1).max(40);

type StoreRow = typeof schema.stores.$inferSelect;

// Every store, saved rows merged over the built-in defaults.
async function loadStores(
  ctx: Ctx,
): Promise<Array<StoreDef & { customLogoKey: string | null }>> {
  const db = ctx.db<typeof schema>();
  const rows = (await db.select().from(schema.stores)) as StoreRow[];
  const byId = new Map(rows.map((r) => [r.id, r]));
  const known = STORE_DEFAULTS.map((def) => {
    const row = byId.get(def.id);
    if (!row) return { ...def, customLogoKey: null as string | null };
    return {
      id: row.id,
      name: row.name,
      tagline: row.tagline,
      theme: row.theme,
      logo: row.logo,
      manager_username: row.managerUsername,
      manager_email: row.managerEmail,
      manager_disabled: row.managerDisabled,
      active: row.active,
      inactive_reason: row.inactiveReason,
      photo_limit_per_ad: row.photoLimitPerAd,
      photo_limit_max: row.photoLimitMax,
      ai_confidence_threshold: row.aiConfidenceThreshold,
      customLogoKey: row.customLogoKey,
    };
  });
  const extra = rows
    .filter((r) => !STORE_DEFAULTS.some((d) => d.id === r.id))
    .map((r) => ({
      id: r.id,
      name: r.name,
      tagline: r.tagline,
      theme: r.theme,
      logo: r.logo,
      manager_username: r.managerUsername,
      manager_email: r.managerEmail,
      manager_disabled: r.managerDisabled,
      active: r.active,
      inactive_reason: r.inactiveReason,
      photo_limit_per_ad: r.photoLimitPerAd,
      photo_limit_max: r.photoLimitMax,
      ai_confidence_threshold: r.aiConfidenceThreshold,
      customLogoKey: r.customLogoKey,
    }));
  return [...known, ...extra];
}

async function loadStore(
  ctx: Ctx,
  storeId: string,
): Promise<(StoreDef & { customLogoKey: string | null }) | null> {
  const all = await loadStores(ctx);
  return all.find((s) => s.id === storeId) ?? null;
}

// Upserts a store row from its current effective values plus a patch —
// used by the banner actions and the manager replacement.
async function saveStore(
  ctx: Ctx,
  storeId: string,
  patch: Partial<{
    name: string;
    tagline: string;
    theme: (typeof BANNER_THEMES)[number];
    logo: (typeof BANNER_LOGOS)[number];
    customLogoKey: string | null;
    managerUsername: string;
    managerEmail: string | null;
    managerDisabled: boolean;
    active: boolean;
    inactiveReason: string | null;
    photoLimitPerAd: number;
    photoLimitMax: number;
    aiConfidenceThreshold: number;
  }>,
): Promise<void> {
  const db = ctx.db<typeof schema>();
  const current = await loadStore(ctx, storeId);
  if (!current) throw new Error(`Loja não encontrada: ${storeId}`);
  const values = {
    id: storeId,
    name: patch.name ?? current.name,
    tagline: patch.tagline ?? current.tagline,
    theme: patch.theme ?? current.theme,
    logo: patch.logo ?? current.logo,
    customLogoKey:
      patch.customLogoKey !== undefined
        ? patch.customLogoKey
        : current.customLogoKey,
    managerUsername: patch.managerUsername ?? current.manager_username,
    managerEmail:
      patch.managerEmail !== undefined
        ? patch.managerEmail
        : current.manager_email,
    managerDisabled: patch.managerDisabled ?? current.manager_disabled,
    active: patch.active ?? current.active,
    inactiveReason:
      patch.inactiveReason !== undefined
        ? patch.inactiveReason
        : current.inactive_reason,
    photoLimitPerAd: patch.photoLimitPerAd ?? current.photo_limit_per_ad,
    photoLimitMax: patch.photoLimitMax ?? current.photo_limit_max,
    aiConfidenceThreshold:
      patch.aiConfidenceThreshold ?? current.ai_confidence_threshold,
    updatedAt: new Date(),
  };
  const existing = (await db
    .select({ id: schema.stores.id })
    .from(schema.stores)
    .where(eq(schema.stores.id, storeId))
    .limit(1)) as Array<{ id: string }>;
  if (existing.length === 0) {
    await db.insert(schema.stores).values(values);
  } else {
    await db
      .update(schema.stores)
      .set(values)
      .where(eq(schema.stores.id, storeId));
  }
}

// Usernames are unique across the WHOLE tool — like an e-mail login:
// a name registered in one store can never be reused in another, so
// each person belongs to exactly ONE store and never has to pick
// between stores at login. True when the name is already taken in a
// store OTHER than `storeId` — as a built-in user, as a saved
// permission row, or as that store's super user of control.
async function usernameTakenElsewhere(
  ctx: Ctx,
  rows: UserPermissionsRow[],
  storeId: string,
  username: string,
): Promise<boolean> {
  for (const [otherStore, names] of Object.entries(STORE_BUILTIN_USERS)) {
    if (otherStore !== storeId && names.includes(username)) return true;
  }
  if (rows.some((r) => r.storeId !== storeId && r.username === username)) {
    return true;
  }
  const stores = await loadStores(ctx);
  return stores.some(
    (s) => s.id !== storeId && s.manager_username === username,
  );
}

const adShape = z.object({
  id: z.number(),
  title: z.string(),
  photo_key: z.string().nullable(),
  price: z.number().nullable(),
  stock: z.number().nullable(),
  sku: z.string().nullable(),
  barcode: z.string().nullable(),
  part_number: z.string().nullable(),
  oem_code: z.string().nullable(),
  ml_id: z.string().nullable(),
  stage: stageEnum,
  notes: z.string().nullable(),
  template_version: z.number().nullable(),
  template_enabled: z.boolean().nullable(),
  // Backend-validated divergence of this ad's published identity
  // (version or switch state) from the current one — computed by
  // listAds, so the panel never has to guess it on the front-end.
  template_outdated: z.boolean(),
  // When the ad was last republished with the then-current identity
  // by the bulk-republish function (ISO string; null when never).
  template_republished_at: z.string().nullable(),
  market_price: z.number().nullable(),
  ml_sync_status: z.enum(["sincronizado", "falhou"]).nullable(),
  ml_sync_message: z.string().nullable(),
  created_at: z.string(),
  updated_at: z.string(),
});

function toAd(row: AdRow, current: TemplateState): z.infer<typeof adShape> {
  return {
    id: row.id,
    title: row.title,
    photo_key: row.photoKey,
    price: row.price,
    stock: row.stock,
    sku: row.sku,
    barcode: row.barcode,
    part_number: row.partNumber,
    oem_code: row.oemCode,
    ml_id: row.mlId,
    stage: row.stage,
    notes: row.notes,
    template_version: row.templateVersion,
    template_enabled: row.templateEnabled,
    template_outdated: templateOutdated(row, current),
    template_republished_at: row.templateRepublishedAt
      ? row.templateRepublishedAt.toISOString()
      : null,
    market_price: row.marketPrice,
    ml_sync_status: row.mlSyncStatus,
    ml_sync_message: row.mlSyncMessage,
    created_at: row.createdAt.toISOString(),
    updated_at: row.updatedAt.toISOString(),
  };
}

const adFields = {
  title: z.string().trim().min(1).max(120),
  photoKey: z.string().max(60).nullable().optional(),
  price: z.number().min(0).max(999999).nullable().optional(),
  stock: z.number().int().min(0).max(99999).nullable().optional(),
  sku: z.string().trim().max(40).nullable().optional(),
  barcode: z.string().trim().max(30).nullable().optional(),
  partNumber: z.string().trim().max(60).nullable().optional(),
  oemCode: z.string().trim().max(60).nullable().optional(),
  mlId: z.string().trim().max(30).nullable().optional(),
  stage: stageEnum.optional(),
  notes: z.string().trim().max(500).nullable().optional(),
};

// The list organizer, server-side: the same five orders the front's
// "Ordenar por" dropdown offers (see ListSort on the client). Both
// listAds and getReportAds share it, so a list and a report never
// disagree on what an order means. The ordering is applied BEFORE
// the offset/limit cut — ordering only the page on screen would
// scramble the list across pages. "recentes" is the default (most
// recently updated first, the order the rows already arrive in);
// price sorts keep ads without a price last, in both directions.
export type ListSortValue =
  | "recentes"
  | "preco_crescente"
  | "preco_decrescente"
  | "nome_az"
  | "nome_za";

const listSortEnum = z.enum([
  "recentes",
  "preco_crescente",
  "preco_decrescente",
  "nome_az",
  "nome_za",
]);

function sortAdRows<T extends AdRow>(rows: T[], sort?: ListSortValue): T[] {
  if (!sort || sort === "recentes") return rows;
  const sorted = [...rows];
  const byTitle = (a: T, b: T) => a.title.localeCompare(b.title, "pt-BR");
  if (sort === "nome_az") sorted.sort(byTitle);
  else if (sort === "nome_za") sorted.sort((a, b) => -byTitle(a, b));
  else {
    const dir = sort === "preco_crescente" ? 1 : -1;
    sorted.sort((a, b) => {
      if (a.price == null && b.price == null) return 0;
      if (a.price == null) return 1; // sem preço sempre por último
      if (b.price == null) return -1;
      return (a.price - b.price) * dir;
    });
  }
  return sorted;
}

function blankToNull(value: string | null | undefined): string | null {
  if (value == null) return null;
  const trimmed = value.trim();
  return trimmed === "" ? null : trimmed;
}

// The ENVIRONMENT config (app_settings): the mock switch (the export's
// isMockEnabled variable) and the two BASE URLs. The mock is a
// fictitious endpoint of its own (mockEndpoint — localhost by
// default): switching mock/real is ONLY swapping which base URL every
// call uses — mockEndpoint while the mock is on, apiEndpoint (the real
// backend) when it is off. Held and read on the SERVER — the front-end
// is an insecure environment and only displays what this says.
async function loadIntegration(ctx: Ctx): Promise<{
  mockEnabled: boolean;
  apiEndpoint: string | null;
  mockEndpoint: string;
  baseUrl: string | null;
}> {
  const db = ctx.db<typeof schema>();
  const rows = await db
    .select({
      m: schema.appSettings.mockEnabled,
      e: schema.appSettings.apiEndpoint,
      me: schema.appSettings.mockEndpoint,
    })
    .from(schema.appSettings)
    .where(eq(schema.appSettings.id, 1))
    .limit(1);
  const mockEnabled = rows[0]?.m ?? true;
  const apiEndpoint = rows[0]?.e ?? null;
  const mockEndpoint = rows[0]?.me ?? DEFAULT_MOCK_ENDPOINT;
  return {
    mockEnabled,
    apiEndpoint,
    mockEndpoint,
    baseUrl: mockEnabled ? mockEndpoint : apiEndpoint,
  };
}

// Validates a base-URL field (real endpoint or mock endpoint): a full
// http/https URL, trailing slashes trimmed; empty clears the field.
function parseBaseUrl(
  raw: string | null | undefined,
): string | null | undefined {
  if (raw === undefined) return undefined;
  const trimmed = raw?.trim() ?? "";
  if (trimmed === "") return null;
  let parsed: URL;
  try {
    parsed = new URL(trimmed);
  } catch {
    throw new Error(
      "O endpoint precisa ser uma URL completa, com https:// no começo.",
    );
  }
  if (parsed.protocol !== "https:" && parsed.protocol !== "http:") {
    throw new Error("O endpoint precisa começar com https:// (ou http://).");
  }
  return trimmed.replace(/\/+$/, "");
}

// fetch with a hard timeout, for the integration handshake: a dead or
// hanging endpoint must fail the step, never hang the action.
async function fetchWithTimeout(
  url: string,
  init?: RequestInit,
): Promise<Response> {
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), 5000);
  try {
    return await fetch(url, { ...init, signal: controller.signal });
  } finally {
    clearTimeout(timer);
  }
}

// Stages in which the ad has a live (or finished) Mercado Livre
// publication — entering Publicado from anywhere else is a (re)publication
// and re-stamps the template version; pausing/resuming does not.
const PUBLISHED_STAGES: ReadonlyArray<AdStage> = [
  "publicado",
  "pausado",
  "finalizado",
];

// Example ads the user explicitly asked to simulate ("os dados são somente
// exemplo, pode simular com fotos"). Seeded once, only into an empty table;
// every row is a normal editable ad afterwards.
const EXAMPLE_ADS: Array<{
  title: string;
  photoKey: string;
  price: number;
  stock: number;
  sku: string;
  mlId: string | null;
  stage: AdStage;
  notes: string | null;
}> = [
  {
    title: "Alternador 130A Hyundai Sonata / Kia Sorento 2006 a 2010",
    photoKey: "alternador",
    price: 749.9,
    stock: 4,
    sku: "ALT-130A-SON",
    mlId: "MLB3841205571",
    stage: "publicado",
    notes: "Anúncio exemplo — edite ou exclua quando quiser.",
  },
  {
    title: "Amortecedor Traseiro a Gás Polo / Virtus / T-Cross / Nivus",
    photoKey: "amortecedor",
    price: 289.9,
    stock: 12,
    sku: "AMT-TRS-VW18",
    mlId: "MLB3912774502",
    stage: "publicado",
    notes: null,
  },
  {
    title: "Amortecedor Dianteiro Bilstein B4 — unidade",
    photoKey: "amortecedor-diant",
    price: 459.0,
    stock: 6,
    sku: "AMT-DNT-BLS",
    mlId: null,
    stage: "revisao",
    notes: "Conferir aplicação antes de publicar.",
  },
  {
    title: "Farol Principal com Máscara Negra — lado esquerdo",
    photoKey: "farol",
    price: 529.9,
    stock: 3,
    sku: "FAR-MN-LE",
    mlId: null,
    stage: "cadastro",
    notes: "Falta confirmar o ano/modelo na descrição.",
  },
  {
    title: "Bomba de Combustível Elétrica Universal 3 Bar",
    photoKey: "bomba",
    price: 189.9,
    stock: 20,
    sku: "BMB-UNV-3BAR",
    mlId: "MLB3774512098",
    stage: "publicado",
    notes: null,
  },
  {
    title: "Kit Embreagem Completo com Atuador Hidráulico",
    photoKey: "embreagem",
    price: 899.9,
    stock: 5,
    sku: "EMB-KIT-AH",
    mlId: null,
    stage: "revisao",
    notes: null,
  },
  {
    title: "Pastilha de Freio Dianteira — jogo com 4 peças",
    photoKey: "pastilha",
    price: 119.9,
    stock: 30,
    sku: "PST-FRT-JG4",
    mlId: "MLB3652098117",
    stage: "publicado",
    notes: null,
  },
  {
    title: "Radiador de Água do Motor com Caixas Plásticas",
    photoKey: "radiador",
    price: 649.9,
    stock: 2,
    sku: "RAD-MOT-CP",
    mlId: null,
    stage: "fotos",
    notes: "Fotos tiradas, falta cadastrar.",
  },
  {
    title: "Retrovisor Externo Fixo Cromado Hilux 1993 a 2001 — par",
    photoKey: "retrovisor",
    price: 349.9,
    stock: 8,
    sku: "RET-HLX-CRM",
    mlId: "MLB3521887640",
    stage: "pausado",
    notes: "Pausado até chegar reposição do espelho.",
  },
  {
    title: "Kit Correia Dentada + Tensor Continental",
    photoKey: "correia",
    price: 399.9,
    stock: 7,
    sku: "COR-KIT-CNT",
    mlId: null,
    stage: "cadastro",
    notes: null,
  },
  {
    title: "Bateria Bosch S6X 60D 12V 60Ah Livre de Manutenção",
    photoKey: "bateria",
    price: 549.9,
    stock: 10,
    sku: "BAT-BSH-60D",
    mlId: "MLB3988112045",
    stage: "publicado",
    notes: null,
  },
];

// ── União's expanded example catalog (pagination test) ──────────────
// The user asked for ~300 registered items in the autopeças store so
// the pagination (10/20/50 per page, numbered window) can really be
// exercised. `seedUniaoCatalog300` tops União's ads up to this total
// with DETERMINISTIC combinations of the parts × vehicles below —
// same input, same catalog — and never touches an existing row: it
// only inserts the missing count, with fresh SKUs (prefix "CAT-").
// Every generated row is a normal example ad afterwards (editable,
// deletable); running the action again adds nothing.
const UNIAO_CATALOG_TARGET = 300;

const BULK_PARTS: Array<{ name: string; base: number; photoKey: string }> = [
  { name: "Alternador 130A", base: 749.9, photoKey: "alternador" },
  { name: "Amortecedor Dianteiro a Gás", base: 389.9, photoKey: "amortecedor-diant" },
  { name: "Amortecedor Traseiro a Gás", base: 289.9, photoKey: "amortecedor" },
  { name: "Farol Principal Máscara Negra", base: 459.9, photoKey: "farol" },
  { name: "Bomba de Combustível Elétrica", base: 189.9, photoKey: "bomba" },
  { name: "Kit Embreagem Completo", base: 899.9, photoKey: "embreagem" },
  { name: "Pastilha de Freio Dianteira", base: 119.9, photoKey: "pastilha" },
  { name: "Radiador de Água do Motor", base: 649.9, photoKey: "radiador" },
  { name: "Retrovisor Externo Elétrico", base: 249.9, photoKey: "retrovisor" },
  { name: "Kit Correia Dentada + Tensor", base: 399.9, photoKey: "correia" },
  { name: "Bateria 60Ah Livre de Manutenção", base: 549.9, photoKey: "bateria" },
  { name: "Motor de Partida 12V", base: 599.9, photoKey: "alternador" },
  { name: "Disco de Freio Ventilado", base: 219.9, photoKey: "pastilha" },
  { name: "Cilindro Mestre de Embreagem", base: 329.9, photoKey: "embreagem" },
  { name: "Bomba d'Água do Motor", base: 279.9, photoKey: "bomba" },
  { name: "Ventoinha do Radiador com Defletor", base: 449.9, photoKey: "radiador" },
  { name: "Lanterna Traseira LED", base: 379.9, photoKey: "farol" },
  { name: "Espelho Retrovisor com Seta", base: 299.9, photoKey: "retrovisor" },
  { name: "Correia Poly-V do Alternador", base: 89.9, photoKey: "correia" },
  { name: "Bateria 70Ah Partida a Frio", base: 629.9, photoKey: "bateria" },
  { name: "Regulador de Voltagem do Alternador", base: 159.9, photoKey: "alternador" },
  { name: "Kit Amortecedor + Batente", base: 519.9, photoKey: "amortecedor" },
  { name: "Farol de Milha com Suporte", base: 199.9, photoKey: "farol" },
  { name: "Refil da Bomba de Combustível", base: 129.9, photoKey: "bomba" },
];

const BULK_VEHICLES: Array<string> = [
  "Gol G5/G6 2008 a 2016",
  "Uno Mille 2004 a 2013",
  "Palio Fire 2001 a 2017",
  "Corsa Classic 2003 a 2016",
  "Onix / Prisma 2013 a 2019",
  "HB20 2012 a 2019",
  "Ka / Fiesta Rocam 2003 a 2014",
  "Sandero / Logan 2008 a 2014",
  "Civic G9 2012 a 2016",
  "Corolla 2009 a 2014",
  "Hilux 2005 a 2015",
  "Strada Working 2009 a 2020",
  "Saveiro G6 2014 a 2023",
  "Montana 2011 a 2021",
  "EcoSport 2003 a 2012",
  "Duster 2012 a 2020",
];

// Stage mix of the generated rows: most are live publications (the
// pagination the user wants to test), the rest spread over the
// funnel so the filters keep working.
const BULK_STAGE_PATTERN: ReadonlyArray<AdStage> = [
  "publicado", "publicado", "publicado", "publicado", "publicado",
  "publicado", "pausado", "publicado", "publicado", "finalizado",
  "publicado", "revisao", "publicado", "pausado", "cadastro",
  "publicado", "publicado", "finalizado", "fotos", "publicado",
];

// Price analysis band: a price is "wrong" when it sits more than 12% away
// from the market median found for the ad.
function priceStatus(
  price: number,
  market: number,
): "ok" | "acima" | "abaixo" {
  if (market <= 0) return "ok";
  const ratio = price / market;
  if (ratio > 1.12) return "acima";
  if (ratio < 0.88) return "abaixo";
  return "ok";
}

// The price-analysis catalog the user asked for: 40 ads total between
// active (publicado) and inactive (pausado). seedPriceCatalog tops the ads
// table up to this target with the simulated items below (the user asked
// to "cadastrar uns 40 itens"); existing ads are never touched.
const PRICE_CATALOG_TARGET = 40;

const PRICE_CATALOG_EXTRA: Array<{
  title: string;
  photoKey: string;
  price: number;
  stock: number;
  sku: string;
  mlId: string | null;
  stage: AdStage;
  notes: string | null;
}> = [
  { title: "Alternador 90A Volkswagen Gol G5 / Voyage 2009 a 2013", photoKey: "alternador", price: 549.9, stock: 3, sku: "ALT-90A-G5", mlId: "MLB3712009841", stage: "publicado", notes: null },
  { title: "Amortecedor Dianteiro Cofap Gol / Saveiro — unidade", photoKey: "amortecedor-diant", price: 329.9, stock: 9, sku: "AMT-DNT-CFP", mlId: "MLB3609871123", stage: "publicado", notes: null },
  { title: "Amortecedor Traseiro Monroe Onix / Prisma 2013 a 2019", photoKey: "amortecedor", price: 259.9, stock: 7, sku: "AMT-TRS-MNR", mlId: "MLB3554112076", stage: "publicado", notes: null },
  { title: "Farol Principal Direito com Máscara Cromada Celta 2007 a 2015", photoKey: "farol", price: 419.9, stock: 4, sku: "FAR-MC-LD", mlId: "MLB3488220915", stage: "publicado", notes: null },
  { title: "Bomba de Combustível Bosch Flex Universal", photoKey: "bomba", price: 219.9, stock: 15, sku: "BMB-FLX-BSH", mlId: "MLB3901776542", stage: "publicado", notes: null },
  { title: "Kit Embreagem Luk Palio / Siena 1.0 Fire", photoKey: "embreagem", price: 649.9, stock: 4, sku: "EMB-LUK-FIRE", mlId: "MLB3445098127", stage: "publicado", notes: null },
  { title: "Pastilha de Freio Traseira Cobreq — jogo", photoKey: "pastilha", price: 99.9, stock: 22, sku: "PST-TRS-CBQ", mlId: "MLB3999002134", stage: "publicado", notes: null },
  { title: "Radiador Valeo Gol G3 / G4 1.0 8v sem Ar", photoKey: "radiador", price: 479.9, stock: 3, sku: "RAD-VLO-G34", mlId: "MLB3331876509", stage: "publicado", notes: null },
  { title: "Retrovisor Externo Manual Direito Corsa 1994 a 2001", photoKey: "retrovisor", price: 159.9, stock: 6, sku: "RET-CRS-MD", mlId: null, stage: "pausado", notes: "Pausado para conferência do encaixe." },
  { title: "Correia Dentada Dayco HB20 1.0 2013 a 2019", photoKey: "correia", price: 139.9, stock: 18, sku: "COR-DYC-HB20", mlId: "MLB3876541209", stage: "publicado", notes: null },
  { title: "Bateria Moura 60Ah 12V Polo Positivo Direito", photoKey: "bateria", price: 499.9, stock: 8, sku: "BAT-MRA-60", mlId: "MLB3765012984", stage: "publicado", notes: null },
  { title: "Alternador 120A Ford Ka / Fiesta Rocam 2008 a 2013", photoKey: "alternador", price: 689.9, stock: 2, sku: "ALT-120A-RCM", mlId: "MLB3210984756", stage: "publicado", notes: null },
  { title: "Amortecedor Dianteiro Nakata HB20 2013 a 2019 — par", photoKey: "amortecedor-diant", price: 579.9, stock: 5, sku: "AMT-DNT-NKT", mlId: "MLB3652098117", stage: "publicado", notes: null },
  { title: "Farol Auxiliar de Milha Universal Redondo com LED", photoKey: "farol", price: 129.9, stock: 25, sku: "FAR-AUX-LED", mlId: null, stage: "pausado", notes: null },
  { title: "Bomba de Direção Hidráulica Corsa / Celta", photoKey: "bomba", price: 389.9, stock: 4, sku: "BMB-DH-CC", mlId: "MLB3109872345", stage: "publicado", notes: null },
  { title: "Kit Embreagem Sachs Gol 1.6 AP Completo", photoKey: "embreagem", price: 779.9, stock: 3, sku: "EMB-SCH-AP16", mlId: "MLB3567812093", stage: "publicado", notes: null },
  { title: "Pastilha de Freio Dianteira Fras-le Civic 2012 a 2016", photoKey: "pastilha", price: 149.9, stock: 14, sku: "PST-FRL-CVC", mlId: "MLB3821094756", stage: "publicado", notes: null },
  { title: "Radiador de Ar Condicionado Condensador Onix 2013 a 2019", photoKey: "radiador", price: 559.9, stock: 2, sku: "RAD-CND-ONX", mlId: null, stage: "pausado", notes: "Pausado até confirmar a foto do encaixe." },
  { title: "Retrovisor Externo Elétrico Esquerdo Onix 2013 a 2019", photoKey: "retrovisor", price: 299.9, stock: 5, sku: "RET-ONX-EE", mlId: "MLB3409876123", stage: "publicado", notes: null },
  { title: "Kit Correia Dentada Gates Uno Fire 1.0 com Tensor", photoKey: "correia", price: 349.9, stock: 6, sku: "COR-GTS-UNO", mlId: "MLB3345098217", stage: "publicado", notes: null },
  { title: "Bateria Heliar 45Ah 12V Livre de Manutenção", photoKey: "bateria", price: 419.9, stock: 9, sku: "BAT-HLR-45", mlId: "MLB3098127456", stage: "publicado", notes: null },
  { title: "Alternador 75A Celta / Corsa 1.0 2003 a 2012", photoKey: "alternador", price: 479.9, stock: 4, sku: "ALT-75A-CC", mlId: "MLB3981204567", stage: "publicado", notes: null },
  { title: "Amortecedor Traseiro Cofap Uno Mille 2004 a 2013 — par", photoKey: "amortecedor", price: 399.9, stock: 7, sku: "AMT-TRS-UNO", mlId: "MLB3276549810", stage: "publicado", notes: null },
  { title: "Farol Principal Esquerdo Gol G4 2006 a 2014 Foco Duplo", photoKey: "farol", price: 379.9, stock: 3, sku: "FAR-G4-FD", mlId: "MLB3150982674", stage: "publicado", notes: null },
  { title: "Bomba de Água Urba Gol / Parati AP 1.6 1.8", photoKey: "bomba", price: 169.9, stock: 11, sku: "BMB-AGU-AP", mlId: null, stage: "pausado", notes: null },
  { title: "Kit Embreagem Valeo Sandero / Logan 1.6 8v", photoKey: "embreagem", price: 719.9, stock: 4, sku: "EMB-VLO-SND", mlId: "MLB3712098456", stage: "publicado", notes: null },
  { title: "Pastilha de Freio Dianteira Jurid Hilux 2006 a 2015", photoKey: "pastilha", price: 189.9, stock: 10, sku: "PST-JRD-HLX", mlId: "MLB3045678912", stage: "publicado", notes: null },
  { title: "Radiador Visconde HB20 1.6 Automático", photoKey: "radiador", price: 619.9, stock: 2, sku: "RAD-VSC-HB20", mlId: "MLB3598012347", stage: "publicado", notes: null },
  { title: "Retrovisor Externo Manual Esquerdo Gol G5 com Pisca", photoKey: "retrovisor", price: 219.9, stock: 6, sku: "RET-G5-ME", mlId: "MLB3465091278", stage: "publicado", notes: null },
];

// Demonstration catalog for the SKU / barcode consultation (lookupByCode).
// In the real system this is the simple base the code modes consult — the
// product data is already known there, so no photo analysis is needed. The
// SKUs match the seeded example ads so the demo codes actually resolve.
const CODE_CATALOG: Array<{
  sku: string;
  barcode: string;
  title: string;
  vehicle: string;
  years: string;
  side: string;
  condition: string;
  partNumber: string;
  oem: string;
  price: number;
  stock: number;
  photoKey: string;
}> = [
  {
    sku: "FAR-MN-LE",
    barcode: "7891234567890",
    title: "Farol Principal com Máscara Negra Fiat Uno — lado esquerdo",
    vehicle: "Fiat Uno Vivace",
    years: "2011 a 2016",
    side: "Esquerdo",
    condition: "Usado",
    partNumber: "51866513",
    oem: "OEM Fiat 51866513",
    price: 349.9,
    stock: 3,
    photoKey: "farol",
  },
  {
    sku: "ALT-130A-SON",
    barcode: "7891001001017",
    title: "Alternador 130A Hyundai Sonata / Kia Sorento",
    vehicle: "Hyundai Sonata / Kia Sorento",
    years: "2006 a 2010",
    side: "Não se aplica",
    condition: "Usado",
    partNumber: "37300-25300",
    oem: "OEM Hyundai 37300-25300",
    price: 749.9,
    stock: 4,
    photoKey: "alternador",
  },
  {
    sku: "PST-FRT-JG4",
    barcode: "7892002002024",
    title: "Pastilha de Freio Dianteira — jogo com 4 peças",
    vehicle: "Aplicação universal (conferir na descrição)",
    years: "—",
    side: "Não se aplica",
    condition: "Novo",
    partNumber: "N-1234",
    oem: "Cobreq N-1234",
    price: 119.9,
    stock: 30,
    photoKey: "pastilha",
  },
  {
    sku: "BMB-UNV-3BAR",
    barcode: "7893003003031",
    title: "Bomba de Combustível Elétrica Universal 3 Bar",
    vehicle: "Universal",
    years: "—",
    side: "Não se aplica",
    condition: "Novo",
    partNumber: "0580454001",
    oem: "OEM Bosch 0580454001",
    price: 189.9,
    stock: 20,
    photoKey: "bomba",
  },
  {
    sku: "BAT-BSH-60D",
    barcode: "7894004004048",
    title: "Bateria Bosch S6X 60D 12V 60Ah Livre de Manutenção",
    vehicle: "Universal",
    years: "—",
    side: "Não se aplica",
    condition: "Novo",
    partNumber: "S6X60D",
    oem: "Bosch S6X 60D",
    price: 549.9,
    stock: 10,
    photoKey: "bateria",
  },
  {
    sku: "AMT-TRS-VW18",
    barcode: "7895005005055",
    title: "Amortecedor Traseiro a Gás Polo / Virtus / T-Cross / Nivus",
    vehicle: "VW Polo / Virtus / T-Cross / Nivus",
    years: "2018 em diante",
    side: "Par",
    condition: "Novo",
    partNumber: "2Q0513049",
    oem: "OEM VW 2Q0513049",
    price: 289.9,
    stock: 12,
    photoKey: "amortecedor",
  },
];

// The second store's catalog: Istranhu Auto Peças, whose focus is
// informática (the user asked for ~40 products with a tech focus).
// Seeded once per store by seedPlatform / seedExampleAds when that store
// has no ads yet. Photos reuse the bundled tech photos by category.
const ISTRANHU_ADS: Array<{
  title: string;
  photoKey: string | null;
  price: number;
  stock: number;
  sku: string;
  mlId: string | null;
  stage: AdStage;
  notes: string | null;
}> = [
  { title: "Notebook Lenovo IdeaPad 1i Core i5 8GB SSD 512GB", photoKey: "notebook", price: 2899.9, stock: 4, sku: "INF-NTB-LNV01", mlId: "MLB4011223301", stage: "publicado", notes: null },
  { title: "Notebook Gamer Acer Nitro 5 RTX 4050 16GB SSD 512GB", photoKey: "notebook", price: 5299.9, stock: 2, sku: "INF-NTB-ACR05", mlId: "MLB4011223302", stage: "publicado", notes: null },
  { title: "Notebook Samsung Galaxy Book2 Core i7 16GB SSD 256GB", photoKey: "notebook", price: 3899.0, stock: 3, sku: "INF-NTB-SAM02", mlId: "MLB4011223303", stage: "publicado", notes: null },
  { title: "Notebook Positivo Motion Celeron 4GB 128GB eMMC", photoKey: "notebook", price: 1499.9, stock: 6, sku: "INF-NTB-POS01", mlId: null, stage: "pausado", notes: "Pausado para atualizar as fotos." },
  { title: "SSD Samsung 980 Pro 500GB NVMe PCIe 4.0", photoKey: "ssd", price: 549.9, stock: 12, sku: "INF-SSD-SAM98", mlId: "MLB4011223305", stage: "publicado", notes: null },
  { title: "SSD Kingston NV2 1TB NVMe PCIe 4.0", photoKey: "ssd", price: 429.9, stock: 20, sku: "INF-SSD-KIN1T", mlId: "MLB4011223306", stage: "publicado", notes: null },
  { title: "SSD Hikvision 256GB NVMe Gen3 M.2 2280", photoKey: "ssd", price: 219.9, stock: 15, sku: "INF-SSD-HIK25", mlId: "MLB4011223307", stage: "publicado", notes: null },
  { title: "SSD WD Green 480GB SATA III 2.5\"", photoKey: "ssd", price: 279.9, stock: 9, sku: "INF-SSD-WDG48", mlId: null, stage: "pausado", notes: null },
  { title: "Placa de Vídeo MSI RTX 5060 Ti Ventus 2X OC 8GB", photoKey: "gpu", price: 2899.9, stock: 3, sku: "INF-GPU-MSI50", mlId: "MLB4011223309", stage: "publicado", notes: null },
  { title: "Placa de Vídeo PCYes GeForce RTX 3060 12GB GDDR6", photoKey: "gpu", price: 1899.9, stock: 4, sku: "INF-GPU-PCY30", mlId: "MLB4011223310", stage: "publicado", notes: null },
  { title: "Placa de Vídeo Duex GeForce GT 730 4GB DDR3", photoKey: "gpu", price: 399.9, stock: 10, sku: "INF-GPU-DUX73", mlId: "MLB4011223311", stage: "publicado", notes: null },
  { title: "Placa de Vídeo ASRock RX 6600 Challenger 8GB", photoKey: "gpu", price: 1599.9, stock: 2, sku: "INF-GPU-ASR66", mlId: "MLB4011223312", stage: "finalizado", notes: "Vendido." },
  { title: "Monitor Gamer SuperFrame Precision 27\" 165Hz IPS Full HD", photoKey: "monitor", price: 1099.9, stock: 5, sku: "INF-MON-SF27", mlId: "MLB4011223313", stage: "publicado", notes: null },
  { title: "Monitor Gamer LG UltraGear 24\" 144Hz 1ms", photoKey: "monitor", price: 899.9, stock: 7, sku: "INF-MON-LG24", mlId: "MLB4011223314", stage: "publicado", notes: null },
  { title: "Monitor Samsung T350 22\" Full HD HDMI", photoKey: "monitor", price: 649.9, stock: 8, sku: "INF-MON-SAM22", mlId: null, stage: "pausado", notes: null },
  { title: "Monitor Portátil 15.6\" USB-C Full HD para Notebook", photoKey: "monitor", price: 799.9, stock: 3, sku: "INF-MON-POR15", mlId: null, stage: "cadastro", notes: null },
  { title: "Memória RAM Crucial 8GB DDR4 3200MHz Desktop", photoKey: "ram", price: 189.9, stock: 25, sku: "INF-RAM-CRU08", mlId: "MLB4011223317", stage: "publicado", notes: null },
  { title: "Memória RAM Kingston Fury Beast 16GB DDR4 RGB", photoKey: "ram", price: 349.9, stock: 14, sku: "INF-RAM-KIN16", mlId: "MLB4011223318", stage: "publicado", notes: null },
  { title: "Memória RAM Corsair Vengeance 32GB DDR5 5200MHz", photoKey: "ram", price: 699.9, stock: 6, sku: "INF-RAM-COR32", mlId: "MLB4011223319", stage: "publicado", notes: null },
  { title: "Kit Memória RAM 2x8GB DDR4 2666MHz para Notebook", photoKey: "ram", price: 329.9, stock: 11, sku: "INF-RAM-KIT16", mlId: "MLB4011223320", stage: "finalizado", notes: "Vendido." },
  { title: "Teclado Mecânico Gamer Redragon Kumara RGB Switch Blue", photoKey: null, price: 229.9, stock: 18, sku: "INF-TEC-RED01", mlId: "MLB4011223321", stage: "publicado", notes: null },
  { title: "Teclado Sem Fio Logitech K380 Bluetooth Multi-Device", photoKey: null, price: 179.9, stock: 9, sku: "INF-TEC-LOG38", mlId: "MLB4011223322", stage: "publicado", notes: null },
  { title: "Mouse Gamer Logitech G502 Hero 25K DPI", photoKey: null, price: 249.9, stock: 13, sku: "INF-MOU-LOG50", mlId: "MLB4011223323", stage: "publicado", notes: null },
  { title: "Mouse Sem Fio Microsoft Bluetooth Mobile 3600", photoKey: null, price: 119.9, stock: 16, sku: "INF-MOU-MIC36", mlId: null, stage: "pausado", notes: null },
  { title: "Headset Gamer HyperX Cloud Stinger Core PC", photoKey: null, price: 299.9, stock: 7, sku: "INF-HED-HYP01", mlId: "MLB4011223325", stage: "publicado", notes: null },
  { title: "Webcam Logitech C920s Pro Full HD com Microfone", photoKey: null, price: 449.9, stock: 5, sku: "INF-WEB-LOG92", mlId: null, stage: "fotos", notes: null },
  { title: "Processador AMD Ryzen 5 5600 3.5GHz Cache 35MB", photoKey: null, price: 749.9, stock: 6, sku: "INF-CPU-AMD56", mlId: "MLB4011223327", stage: "publicado", notes: null },
  { title: "Processador Intel Core i5 12400F 2.5GHz LGA 1700", photoKey: null, price: 899.9, stock: 4, sku: "INF-CPU-INT12", mlId: "MLB4011223328", stage: "finalizado", notes: "Vendido." },
  { title: "Placa-Mãe Gigabyte B550M Aorus Elite AM4", photoKey: null, price: 799.9, stock: 5, sku: "INF-MOB-GIG55", mlId: "MLB4011223329", stage: "publicado", notes: null },
  { title: "Placa-Mãe ASUS Prime H610M-E D4 LGA 1700", photoKey: null, price: 549.9, stock: 6, sku: "INF-MOB-ASU61", mlId: "MLB4011223330", stage: "publicado", notes: null },
  { title: "Fonte Corsair CV650 650W 80 Plus Bronze", photoKey: null, price: 399.9, stock: 9, sku: "INF-PSU-COR65", mlId: "MLB4011223331", stage: "publicado", notes: null },
  { title: "Fonte Redragon RGPS 500W 80 Plus Bronze", photoKey: null, price: 279.9, stock: 12, sku: "INF-PSU-RED50", mlId: null, stage: "pausado", notes: null },
  { title: "Gabinete Gamer Mid Tower Vidro Temperado com 3 Fans RGB", photoKey: null, price: 349.9, stock: 4, sku: "INF-GAB-GAM01", mlId: "MLB4011223333", stage: "publicado", notes: null },
  { title: "Cooler para Processador Air Cooler com Fan RGB 120mm", photoKey: null, price: 129.9, stock: 20, sku: "INF-CLR-AIR01", mlId: "MLB4011223334", stage: "publicado", notes: null },
  { title: "HD Externo Portátil Seagate 2TB USB 3.0", photoKey: null, price: 449.9, stock: 8, sku: "INF-HDE-SEA2T", mlId: "MLB4011223335", stage: "finalizado", notes: "Vendido." },
  { title: "Pen Drive Kingston DataTraveler 128GB USB 3.2", photoKey: null, price: 69.9, stock: 40, sku: "INF-PEN-KIN12", mlId: "MLB4011223336", stage: "publicado", notes: null },
  { title: "Roteador TP-Link Archer C6 Wi-Fi AC1200 Dual Band", photoKey: null, price: 259.9, stock: 10, sku: "INF-ROT-TPL06", mlId: "MLB4011223337", stage: "publicado", notes: null },
  { title: "Impressora Multifuncional Epson EcoTank L3250 Wi-Fi", photoKey: null, price: 1149.9, stock: 3, sku: "INF-IMP-EPS32", mlId: "MLB4011223338", stage: "finalizado", notes: "Vendido." },
  { title: "Hub USB 3.0 com 7 Portas e Fonte de Alimentação", photoKey: null, price: 99.9, stock: 22, sku: "INF-HUB-USB07", mlId: null, stage: "revisao", notes: null },
  { title: "Cadeira Gamer Ergonômica Reclinável com Apoio Lombar", photoKey: null, price: 999.9, stock: 2, sku: "INF-CAD-GAM01", mlId: null, stage: "fotos", notes: null },
];

type ExampleAd = {
  title: string;
  photoKey: string | null;
  price: number;
  stock: number;
  sku: string;
  mlId: string | null;
  stage: AdStage;
  notes: string | null;
};

type CodeCatalogEntry = {
  sku: string;
  barcode: string;
  title: string;
  vehicle: string;
  years: string;
  side: string;
  condition: string;
  partNumber: string;
  oem: string;
  price: number;
  stock: number;
  photoKey: string;
};

// ── The catalogs live in the mock JSON now ───────────────────────────
// The arrays above are only the BOOTSTRAP copy: the first document
// written carries them into the JSON (`catalogos`), and from then on
// the seed/lookup actions read the catalogs FROM the document — edit
// the JSON (Integração → importar) and the seeds follow it. Same for
// the built-in defaults (`padroes`): store defaults, built-in users
// and e-mails, permission defaults, the user limit, the price-catalog
// target/band and the default identity HTML travel in the document.
function bootstrapExtras(): MockExtras {
  return {
    catalogos: {
      anuncios_exemplo: {
        uniao: EXAMPLE_ADS.map((a) => ({ ...a })),
        istranhu: ISTRANHU_ADS.map((a) => ({ ...a })),
      },
      precos_extra: PRICE_CATALOG_EXTRA.map((a) => ({ ...a })),
      consulta_codigos: CODE_CATALOG.map((a) => ({ ...a })),
    },
    padroes: {
      lojas: STORE_DEFAULTS,
      usuarios_embutidos: STORE_BUILTIN_USERS,
      emails_embutidos: BUILTIN_EMAILS,
      permissoes_padrao: PERMISSION_DEFAULTS,
      novo_usuario_padrao: NEW_USER_DEFAULTS,
      limite_usuarios_por_loja: MAX_USERS_PER_STORE,
      catalogo_precos_alvo: PRICE_CATALOG_TARGET,
      faixa_preco_percent: 12,
      modelo_html_padrao: DEFAULT_AD_TEMPLATE.html,
      antiforgery:
        "opcional — pode ficar desabilitado no backend ou responder sempre o mesmo token",
    },
  };
}

function recStr(r: Record<string, unknown>, k: string, fb: string): string {
  const v = r[k];
  return typeof v === "string" ? v : fb;
}

function recStrOrNull(r: Record<string, unknown>, k: string): string | null {
  const v = r[k];
  return typeof v === "string" ? v : null;
}

function recNum(r: Record<string, unknown>, k: string, fb: number): number {
  const v = r[k];
  return typeof v === "number" && Number.isFinite(v) ? v : fb;
}

function toExampleAd(r: Record<string, unknown>): ExampleAd {
  const stage = recStr(r, "stage", "fotos");
  return {
    title: recStr(r, "title", "Anúncio"),
    photoKey: recStrOrNull(r, "photoKey"),
    price: recNum(r, "price", 0),
    stock: recNum(r, "stock", 0),
    sku: recStr(r, "sku", ""),
    mlId: recStrOrNull(r, "mlId"),
    stage: (AD_STAGES as readonly string[]).includes(stage)
      ? (stage as AdStage)
      : "fotos",
    notes: recStrOrNull(r, "notes"),
  };
}

function toCodeEntry(r: Record<string, unknown>): CodeCatalogEntry {
  return {
    sku: recStr(r, "sku", ""),
    barcode: recStr(r, "barcode", ""),
    title: recStr(r, "title", ""),
    vehicle: recStr(r, "vehicle", ""),
    years: recStr(r, "years", ""),
    side: recStr(r, "side", ""),
    condition: recStr(r, "condition", ""),
    partNumber: recStr(r, "partNumber", ""),
    oem: recStr(r, "oem", ""),
    price: recNum(r, "price", 0),
    stock: recNum(r, "stock", 0),
    photoKey: recStr(r, "photoKey", ""),
  };
}

type CatalogSet = {
  byStore: Record<string, ExampleAd[]>;
  priceExtra: ExampleAd[];
  codeCatalog: CodeCatalogEntry[];
};

// The catalogs in force: the ones saved in the mock JSON document
// when it has them; the code bootstrap copy only while no document
// carries them yet.
async function loadCatalogs(ctx: Ctx): Promise<CatalogSet> {
  const stored = await readStoredCatalogs(ctx).catch(() => null);
  if (!stored) {
    return {
      byStore: { uniao: EXAMPLE_ADS, istranhu: ISTRANHU_ADS },
      priceExtra: PRICE_CATALOG_EXTRA,
      codeCatalog: CODE_CATALOG,
    };
  }
  const byStore: Record<string, ExampleAd[]> = {};
  for (const [key, list] of Object.entries(stored.anuncios_exemplo)) {
    byStore[key] = list.map(toExampleAd);
  }
  return {
    byStore,
    priceExtra: stored.precos_extra.map(toExampleAd),
    codeCatalog: stored.consulta_codigos.map(toCodeEntry),
  };
}

async function catalogForStore(
  ctx: Ctx,
  storeId: string,
): Promise<ExampleAd[]> {
  // The clothing store starts with NO catalog at all — it exists only
  // to validate the super-user registration flow.
  if (storeId === "vestuario") return [];
  const catalogs = await loadCatalogs(ctx);
  return catalogs.byStore[storeId] ?? [];
}

// Persists the mock's JSON document after a change, writing the
// bootstrap catalogs/defaults into it the first time (afterwards the
// document's own sections are carried over untouched). EVERY mutation
// calls this — creating, editing or removing anything (insert /
// remove) feeds the JSON, so the mock's save file is never behind.
async function persistMock(ctx: Ctx): Promise<MockDocument> {
  const existing = await readStoredExtras(ctx).catch(
    () => ({ catalogos: null, padroes: null }) as MockExtras,
  );
  const boot = bootstrapExtras();
  return persistMockDocument(ctx, undefined, {
    catalogos: existing.catalogos ?? (boot.catalogos as MockCatalogs),
    padroes: existing.padroes ?? boot.padroes,
  });
}

// persistMock that never breaks the flow that triggered it: the
// document is rebuilt again on the next write or read anyway.
async function persistMockQuiet(ctx: Ctx): Promise<void> {
  try {
    await persistMock(ctx);
  } catch {
    // The working tables are the source of the next rebuild.
  }
}


// ── Login credentials (MVP, verified on the server) ──────────────────
// No password exists anywhere in the client: the login is checked
// HERE, against the PER-USER password hashes in the user_credentials
// table — which travel into the mock JSON under `credenciais`, so the
// users and their hashes are data in the mock's save file, not code.
// The two hashes below are only the SEED values used when a person's
// credential row is first created (the provisional MVP accesses —
// the admin's own and the common one every user starts with), so the
// logins that work today keep working; from then on each user has
// his OWN hash, and generating a new password rewrites his row (and
// the JSON). The real system replaces all of this with Keycloak.
const LOGIN_SALT = "painel-ml-mvp-v1";
const ADMIN_PASSWORD_HASH =
  "af3aa8083b75a2c69910a663dda4fa97fa0dd16f468c9c5368936bdf21fa4cd0";
const COMMON_PASSWORD_HASH =
  "df497003ce041b632d8e48381569990853707d5bc1291dfc03b2f916dcbad6e5";

async function loginPasswordHash(password: string): Promise<string> {
  const data = new TextEncoder().encode(`${LOGIN_SALT}:${password}`);
  const digest = await crypto.subtle.digest("SHA-256", data);
  return [...new Uint8Array(digest)]
    .map((b) => b.toString(16).padStart(2, "0"))
    .join("");
}

function hashesEqual(a: string, b: string): boolean {
  if (a.length !== b.length) return false;
  let diff = 0;
  for (let i = 0; i < a.length; i++) {
    diff |= a.charCodeAt(i) ^ b.charCodeAt(i);
  }
  return diff === 0;
}

type CredentialRow = typeof schema.userCredentials.$inferSelect;

// Creates the credential rows that are missing: the platform admin
// and every known person (built-ins, saved permission rows, store
// managers) start with the provisional MVP hash for their kind.
// Existing rows are never touched — a generated password survives.
async function ensureCredentials(ctx: Ctx): Promise<CredentialRow[]> {
  const db = ctx.db<typeof schema>();
  const existing = await db.select().from(schema.userCredentials);
  const have = new Set(existing.map((r) => r.username));
  const fresh: Array<typeof schema.userCredentials.$inferInsert> = [];
  if (!have.has("admin")) {
    fresh.push({
      username: "admin",
      storeId: null,
      role: "admin",
      passwordHash: ADMIN_PASSWORD_HASH,
      updatedAt: new Date(),
    });
  }
  const rows = await db.select().from(schema.userPermissions);
  const stores = await loadStores(ctx);
  const people = new Map<string, string>();
  for (const store of stores) {
    for (const u of registeredStoreUsers(store.id, rows)) {
      people.set(u.username, store.id);
    }
    if (store.manager_username) people.set(store.manager_username, store.id);
  }
  for (const [username, storeId] of people) {
    if (!have.has(username)) {
      fresh.push({
        username,
        storeId,
        role: "comum",
        passwordHash: COMMON_PASSWORD_HASH,
        updatedAt: new Date(),
      });
    }
  }
  for (const values of fresh) {
    await db.insert(schema.userCredentials).values(values);
  }
  return [...existing, ...(fresh as CredentialRow[])];
}

// A generated password in the mock is deliberately tiny — 3
// characters — because nothing is really sent anywhere: the person
// who generated it is TOLD the password on screen, temporarily, and
// only its hash is kept (in the credential row and, from there, in
// the mock JSON). In the real system the endpoint generates and
// sends it instead; no e-mail or password ever leaves from here.
const MOCK_PASSWORD_ALPHABET = "abcdefghjkmnpqrstuvwxyz23456789";

function generateMockPassword(): string {
  const bytes = new Uint8Array(3);
  crypto.getRandomValues(bytes);
  return [...bytes]
    .map((b) => MOCK_PASSWORD_ALPHABET[b % MOCK_PASSWORD_ALPHABET.length])
    .join("");
}

// Sets ONE person's password: hashes it and upserts his credential
// row. This is the single write path every password generation uses.
async function setCredentialPassword(
  ctx: Ctx,
  username: string,
  storeId: string | null,
  plainPassword: string,
): Promise<void> {
  const db = ctx.db<typeof schema>();
  const hash = await loginPasswordHash(plainPassword);
  const existing = await db
    .select({ username: schema.userCredentials.username })
    .from(schema.userCredentials)
    .where(eq(schema.userCredentials.username, username))
    .limit(1);
  if (existing.length > 0) {
    await db
      .update(schema.userCredentials)
      .set({ passwordHash: hash, storeId, updatedAt: new Date() })
      .where(eq(schema.userCredentials.username, username));
  } else {
    await db.insert(schema.userCredentials).values({
      username,
      storeId,
      role: username === "admin" ? "admin" : "comum",
      passwordHash: hash,
      updatedAt: new Date(),
    });
  }
}

function newSessionToken(): string {
  const bytes = new Uint8Array(24);
  crypto.getRandomValues(bytes);
  return [...bytes].map((b) => b.toString(16).padStart(2, "0")).join("");
}

// updateSettings answers whether the BACKEND validated a change in the
// visual identity on this save (template_changed) and the identity
// version now in force (template_version). The front-end shows the
// "published ads diverged" notice from THIS answer, never from its own
// comparison. MVP mock: any save that touches the identity (the HTML or
// the enabled/disabled switch) reports a change and bumps the version —
// the real backend will do the actual comparison later.
const updateSettingsResponse = z.object({
  ok: z.literal(true),
  template_changed: z.boolean(),
  template_version: z.number(),
});

export const Actions = {
  login: defineAction({
    description:
      "Verifies a login on the server (the client carries no passwords): the password's hash is checked against THAT user's own credential hash — the same hash that lives in the mock JSON's credenciais section. The platform admin gets role 'admin'; a store user (built-in, registered later, or a store's super user of control) gets role 'comum'. On success it returns the username, the role and a fresh session token; on a wrong user or password it returns ok=false with nulls.",
    request: z.object({
      username: z.string().trim().min(1).max(40),
      password: z.string().min(1).max(80),
    }),
    response: z.object({
      ok: z.boolean(),
      username: z.string().nullable(),
      role: z.enum(["admin", "comum"]).nullable(),
      token: z.string().nullable(),
    }),
    async handler(
      ctx,
      args,
    ): Promise<{
      ok: boolean;
      username: string | null;
      role: "admin" | "comum" | null;
      token: string | null;
    }> {
      const denied = {
        ok: false,
        username: null,
        role: null,
        token: null,
      } as const;
      const username = args.username.toLowerCase();
      const digest = await loginPasswordHash(args.password);
      // The credential rows are the user base: a person only logs in
      // with a credential of his own (seeded on first use with the
      // provisional MVP hash, replaced whenever a new password is
      // generated for him).
      const creds = await ensureCredentials(ctx);
      const mine = creds.find((c) => c.username === username);
      if (!mine || !hashesEqual(digest, mine.passwordHash)) return denied;
      return {
        ok: true,
        username,
        role: mine.role,
        token: newSessionToken(),
      };
    },
  }),

  listAds: defineAction({
    description:
      "Lists ONE store's ads — the cards list of the painel, which IS the publications list (there is no separate recent-publications function). PAGINATED on the server: with offset/limit the backend returns ONLY that page of cards (page sizes are 10, 20 or 50, per the pagination config), applying the stage filter, the search AND the sort (the organizer: recentes, preco_crescente, preco_decrescente, nome_az or nome_za) BEFORE slicing, so the front never brings every element. counts always carries the full per-stage counts of the store and total the store's full ad count; filtered_total is how many ads match the stage/search filters. Without offset/limit it returns every matching ad. Each ad also carries template_outdated, validated HERE on the backend: true when a publicado/pausado ad's published identity state (template version or HTML switch state) differs from the current one.",
    request: z.object({
      storeId: storeIdSchema,
      offset: z.number().int().min(0).optional(),
      limit: pageSizeEnum.optional(),
      stage: stageEnum.optional(),
      search: z.string().max(120).optional(),
      // The organizer of the Painel: the same sort getReportAds
      // takes, applied here before the page cut.
      sort: listSortEnum.optional(),
    }),
    response: z.object({
      ads: z.array(adShape),
      counts: z.record(z.string(), z.number()),
      total: z.number(),
      filtered_total: z.number(),
      offset: z.number(),
      limit: z.number(),
    }),
    async handler(ctx, args) {
      const db = ctx.db<typeof schema>();
      const rows = await db
        .select()
        .from(schema.ads)
        .where(eq(schema.ads.storeId, args.storeId))
        .orderBy(desc(schema.ads.updatedAt), desc(schema.ads.id));
      const current = await currentTemplateState(ctx);
      const counts: Record<string, number> = {};
      for (const stage of AD_STAGES) counts[stage] = 0;
      for (const row of rows) counts[row.stage] = (counts[row.stage] ?? 0) + 1;
      const q = (args.search ?? "").trim().toLowerCase();
      const filtered = rows.filter((row) => {
        if (args.stage && row.stage !== args.stage) return false;
        if (!q) return true;
        return (
          row.title.toLowerCase().includes(q) ||
          (row.sku ?? "").toLowerCase().includes(q) ||
          (row.barcode ?? "").toLowerCase().includes(q) ||
          (row.mlId ?? "").toLowerCase().includes(q)
        );
      });
      // The organizer's order, before the page cut.
      const ordered = sortAdRows(filtered, args.sort);
      const offset = args.offset ?? 0;
      const limit = args.limit ?? ordered.length;
      const page = ordered.slice(offset, offset + limit);
      return {
        ads: page.map((row) => toAd(row, current)),
        counts,
        total: rows.length,
        filtered_total: filtered.length,
        offset,
        limit,
      };
    },
  }),

  getReportAds: defineAction({
    description:
      "Returns ONE page of ONE report of ONE store, paginated on the server with offset + limit — every paginated list in the system works this way: the front asks for exactly one page (offset = page × limit) and renders only it. The report kinds mirror the Relatórios screen: abertos (fotos/cadastro/revisao), publicados, pausados, finalizados and vendas (the finalizados, whose gain the front computes with the sales-fee percentage). The optional sort is the screen's organizer — recentes (default), preco_crescente, preco_decrescente, nome_az or nome_za — applied before the offset/limit cut. The response also carries the report's TOTAL row count, so the front knows how many pages exist. The PDF/Excel export calls this same action with offset 0 and a limit covering the whole report, in the sort on screen — the export always takes EVERYTHING, never just the page on screen.",
    request: z.object({
      storeId: storeIdSchema,
      report: z.enum([
        "abertos",
        "publicados",
        "pausados",
        "finalizados",
        "vendas",
      ]),
      offset: z.number().int().min(0).max(100000),
      limit: z.number().int().min(1).max(1000),
      // The organizer of the Relatórios screen: the ordering is
      // applied HERE, before the offset/limit cut — ordering only
      // the page on screen would scramble the report across pages.
      // "recentes" is the default (most recently updated first);
      // price sorts keep ads without a price last, in both
      // directions.
      sort: listSortEnum.optional(),
    }),
    response: z.object({
      ads: z.array(adShape),
      total: z.number(),
    }),
    async handler(ctx, args) {
      const db = ctx.db<typeof schema>();
      const stagesByReport: Record<string, Array<(typeof AD_STAGES)[number]>> = {
        abertos: ["fotos", "cadastro", "revisao"],
        publicados: ["publicado"],
        pausados: ["pausado"],
        finalizados: ["finalizado"],
        vendas: ["finalizado"],
      };
      const stages = stagesByReport[args.report] ?? ["finalizado"];
      const all = await db
        .select()
        .from(schema.ads)
        .where(eq(schema.ads.storeId, args.storeId))
        .orderBy(desc(schema.ads.updatedAt), desc(schema.ads.id));
      // The json-db layer has no inArray — the stage filter runs in
      // memory, like listAds's stage filter does.
      const reportRows = all.filter((row) => stages.includes(row.stage));
      const current = await currentTemplateState(ctx);
      const sorted = sortAdRows(reportRows, args.sort);
      const pageRows = sorted.slice(args.offset, args.offset + args.limit);
      return {
        ads: pageRows.map((row) => toAd(row, current)),
        total: reportRows.length,
      };
    },
  }),

  getRepublishQueue: defineAction({
    description:
      "Returns ONE page of ONE store's bulk-republish queue — the live publications (publicado/pausado) the backend flags template_outdated — paginated on the server with offset + limit, like every paginated list in the system: the front asks for exactly one page (offset = page × limit, the queue's own page size of 10, 20 or 50) and renders only it, so the queue is worked little by little, one batch at a time. The optional sort is the screen's organizer — recentes (default), preco_crescente, preco_decrescente, nome_az or nome_za — applied before the offset/limit cut. The response also carries the queue's TOTAL row count, so the front knows how many pages exist.",
    request: z.object({
      storeId: storeIdSchema,
      offset: z.number().int().min(0).max(100000),
      limit: z.number().int().min(1).max(1000),
      // The organizer of the republication screen: the ordering is
      // applied HERE, before the offset/limit cut — ordering only
      // the page on screen would scramble the queue across pages.
      // "recentes" is the default (most recently updated first);
      // price sorts keep ads without a price last, in both
      // directions.
      sort: listSortEnum.optional(),
    }),
    response: z.object({
      ads: z.array(adShape),
      total: z.number(),
    }),
    async handler(ctx, args) {
      const db = ctx.db<typeof schema>();
      const all = await db
        .select()
        .from(schema.ads)
        .where(eq(schema.ads.storeId, args.storeId))
        .orderBy(desc(schema.ads.updatedAt), desc(schema.ads.id));
      const current = await currentTemplateState(ctx);
      const queue = all.filter((row) => templateOutdated(row, current));
      // The organizer's order, before the page cut — the same shared
      // sort listAds and getReportAds use.
      const sorted = sortAdRows(queue, args.sort);
      const pageRows = sorted.slice(args.offset, args.offset + args.limit);
      return {
        ads: pageRows.map((row) => toAd(row, current)),
        total: queue.length,
      };
    },
  }),

  getRepublishCount: defineAction({
    description:
      "Counts ONE store's ads the backend currently flags template_outdated — the size of the bulk-republish queue, searched ON ITS OWN. The home screen asks for this count when it is entered (and after anything that can move it), because the number changes two ways — the identity changes in Configurações, or an ad is moved into Publicado — and the cached ads list alone would keep showing the old value: the 'Republicar identidade' button only exists when this count is above zero, and its badge is this count.",
    request: z.object({
      storeId: storeIdSchema,
    }),
    response: z.object({
      count: z.number(),
    }),
    async handler(ctx, args) {
      const db = ctx.db<typeof schema>();
      const all = await db
        .select()
        .from(schema.ads)
        .where(eq(schema.ads.storeId, args.storeId));
      const current = await currentTemplateState(ctx);
      return {
        count: all.filter((row) => templateOutdated(row, current)).length,
      };
    },
  }),

  createAd: defineAction({
    description: "Creates a new ad in ONE store's funnel with the given fields.",
    request: z.object({ storeId: storeIdSchema, ...adFields }),
    response: z.object({ id: z.number() }),
    async handler(ctx, args) {
      const db = ctx.db<typeof schema>();
      const stage = args.stage ?? "fotos";
      // Born already published: it goes out with the CURRENT identity
      // state — the HTML version and the switch state.
      const bornPublished = PUBLISHED_STAGES.includes(stage)
        ? await currentTemplateState(ctx)
        : null;
      const result = await db
        .insert(schema.ads)
        .values({
          storeId: args.storeId,
          title: args.title,
          photoKey: args.photoKey ?? null,
          price: args.price ?? null,
          stock: args.stock ?? null,
          sku: blankToNull(args.sku),
          barcode: blankToNull(args.barcode),
          partNumber: blankToNull(args.partNumber),
          oemCode: blankToNull(args.oemCode),
          mlId: blankToNull(args.mlId),
          stage,
          notes: blankToNull(args.notes),
          templateVersion: bornPublished?.version ?? null,
          templateEnabled: bornPublished?.enabled ?? null,
        })
        .returning({ id: schema.ads.id });
      const inserted = result[0];
      if (!inserted) throw new Error("createAd: insert returned no rows");
      await persistMockQuiet(ctx);
      ctx.invalidateQueries();
      return { id: inserted.id };
    },
  }),

  updateAd: defineAction({
    description: "Updates the editable fields of one ad by id.",
    request: z.object({ id: z.number().int().positive(), ...adFields }),
    response: z.object({ ok: z.literal(true) }),
    async handler(ctx, args): Promise<{ ok: true }> {
      const db = ctx.db<typeof schema>();
      const stage = args.stage ?? "fotos";
      // (Re)publishing stamps the CURRENT visual-identity state
      // (version + switch) on the ad; any other edit keeps the state
      // it was published with.
      const existing = await db
        .select({
          stage: schema.ads.stage,
          templateVersion: schema.ads.templateVersion,
        })
        .from(schema.ads)
        .where(eq(schema.ads.id, args.id))
        .limit(1);
      const before = existing[0];
      const republishing =
        stage === "publicado" &&
        (!before || !PUBLISHED_STAGES.includes(before.stage));
      // (Re)publishing re-stamps the CURRENT identity state (version
      // and switch) on the ad.
      const restamp = republishing ? await currentTemplateState(ctx) : null;
      await db
        .update(schema.ads)
        .set({
          title: args.title,
          photoKey: args.photoKey ?? null,
          price: args.price ?? null,
          stock: args.stock ?? null,
          sku: blankToNull(args.sku),
          barcode: blankToNull(args.barcode),
          partNumber: blankToNull(args.partNumber),
          oemCode: blankToNull(args.oemCode),
          mlId: blankToNull(args.mlId),
          stage,
          notes: blankToNull(args.notes),
          ...(restamp
            ? {
                templateVersion: restamp.version,
                templateEnabled: restamp.enabled,
              }
            : {}),
          updatedAt: new Date(),
        })
        .where(eq(schema.ads.id, args.id));
      await persistMockQuiet(ctx);
      ctx.invalidateQueries();
      return { ok: true };
    },
  }),

  setAdStage: defineAction({
    description: "Moves one ad to a different funnel stage.",
    request: z.object({
      id: z.number().int().positive(),
      stage: stageEnum,
    }),
    response: z.object({ ok: z.literal(true) }),
    async handler(ctx, args): Promise<{ ok: true }> {
      const db = ctx.db<typeof schema>();
      const existing = await db
        .select({ stage: schema.ads.stage })
        .from(schema.ads)
        .where(eq(schema.ads.id, args.id))
        .limit(1);
      const before = existing[0];
      const republishing =
        args.stage === "publicado" &&
        (!before || !PUBLISHED_STAGES.includes(before.stage));
      const restamp = republishing ? await currentTemplateState(ctx) : null;
      await db
        .update(schema.ads)
        .set({
          stage: args.stage,
          ...(restamp
            ? {
                templateVersion: restamp.version,
                templateEnabled: restamp.enabled,
              }
            : {}),
          updatedAt: new Date(),
        })
        .where(eq(schema.ads.id, args.id));
      await persistMockQuiet(ctx);
      ctx.invalidateQueries();
      return { ok: true };
    },
  }),

  deleteAd: defineAction({
    description: "Deletes one ad by id.",
    request: z.object({ id: z.number().int().positive() }),
    response: z.object({ ok: z.literal(true) }),
    async handler(ctx, args): Promise<{ ok: true }> {
      const db = ctx.db<typeof schema>();
      await db.delete(schema.ads).where(eq(schema.ads.id, args.id));
      await persistMockQuiet(ctx);
      ctx.invalidateQueries();
      return { ok: true };
    },
  }),

  seedExampleAds: defineAction({
    description:
      "Seeds ONE store's simulated example catalog (União: auto parts; Istranhu: informática), only when that store has no ads yet.",
    request: z.object({ storeId: storeIdSchema.default("uniao") }),
    response: z.object({ seeded: z.number() }),
    async handler(ctx, args) {
      const db = ctx.db<typeof schema>();
      const existing = await db
        .select({ id: schema.ads.id })
        .from(schema.ads)
        .where(eq(schema.ads.storeId, args.storeId))
        .limit(1);
      if (existing.length > 0) return { seeded: 0 };
      const catalog = await catalogForStore(ctx, args.storeId);
      if (catalog.length === 0) return { seeded: 0 };
      const now = Date.now();
      await db.insert(schema.ads).values(
        catalog.map((ad, index) => ({
          storeId: args.storeId,
          title: ad.title,
          photoKey: ad.photoKey,
          price: ad.price,
          stock: ad.stock,
          sku: ad.sku,
          mlId: ad.mlId,
          stage: ad.stage,
          notes: ad.notes,
          createdAt: new Date(now - index * 60_000),
          updatedAt: new Date(now - index * 60_000),
        })),
      );
      await persistMockQuiet(ctx);
      ctx.invalidateQueries();
      return { seeded: catalog.length };
    },
  }),

  seedPlatform: defineAction({
    description:
      "One-time platform seed: persists the stores (União and Istranhu with their super users — otavio in União, douglas in Istranhu — and Veste Bem Modas, a clothing store with NO users, NO ads and NO super user registered, kept empty on purpose), registers Istranhu's built-in users with their default releases (douglas view + banner as its super user, joao nothing), and seeds each store's example catalog when that store has no ads. Idempotent — it never overwrites existing rows, prices or permissions.",
    request: z.object({}),
    response: z.object({
      stores: z.number(),
      users: z.number(),
      ads: z.number(),
    }),
    async handler(ctx) {
      const db = ctx.db<typeof schema>();
      let storesSeeded = 0;
      let usersSeeded = 0;
      let adsSeeded = 0;
      for (const def of STORE_DEFAULTS) {
        const existing = await db
          .select({ id: schema.stores.id })
          .from(schema.stores)
          .where(eq(schema.stores.id, def.id))
          .limit(1);
        if (existing.length === 0) {
          await db.insert(schema.stores).values({
            id: def.id,
            name: def.name,
            tagline: def.tagline,
            theme: def.theme,
            logo: def.logo,
            managerUsername: def.manager_username,
            managerEmail: def.manager_email,
            managerDisabled: def.manager_disabled,
            active: def.active,
            inactiveReason: def.inactive_reason,
            photoLimitPerAd: def.photo_limit_per_ad,
            photoLimitMax: def.photo_limit_max,
            aiConfidenceThreshold: def.ai_confidence_threshold,
            updatedAt: new Date(),
          });
          storesSeeded += 1;
        }
      }
      // EVERY store's built-in users as real rows, so the store starts
      // with exactly the releases the user described — and so the
      // users and their flags exist as DATA (rows, and therefore in
      // the mock JSON), not only as code defaults.
      for (const def of STORE_DEFAULTS) {
        const rowsHere = await db
          .select()
          .from(schema.userPermissions)
          .where(eq(schema.userPermissions.storeId, def.id));
        if (rowsHere.length > 0) continue;
        const now = new Date();
        for (const name of STORE_BUILTIN_USERS[def.id] ?? []) {
          const d = PERMISSION_DEFAULTS[def.id]?.[name] ?? NEW_USER_DEFAULTS;
          await db.insert(schema.userPermissions).values({
            storeId: def.id,
            username: name,
            email: BUILTIN_EMAILS[def.id]?.[name] ?? null,
            ...permissionColumns(d),
            updatedAt: now,
          });
          usersSeeded += 1;
        }
      }
      // And every known person gets his credential row (his own
      // password hash) — seeded with the provisional MVP hashes, so
      // the logins that work today keep working.
      await ensureCredentials(ctx);
      for (const def of STORE_DEFAULTS) {
        const existing = await db
          .select({ id: schema.ads.id })
          .from(schema.ads)
          .where(eq(schema.ads.storeId, def.id))
          .limit(1);
        if (existing.length > 0) continue;
        const catalog = await catalogForStore(ctx, def.id);
        if (catalog.length === 0) continue;
        const now = Date.now();
        await db.insert(schema.ads).values(
          catalog.map((ad, index) => ({
            storeId: def.id,
            title: ad.title,
            photoKey: ad.photoKey,
            price: ad.price,
            stock: ad.stock,
            sku: ad.sku,
            mlId: ad.mlId,
            stage: ad.stage,
            notes: ad.notes,
            createdAt: new Date(now - index * 60_000),
            updatedAt: new Date(now - index * 60_000),
          })),
        );
        adsSeeded += catalog.length;
      }
      await persistMockQuiet(ctx);
      ctx.invalidateQueries();
      return { stores: storesSeeded, users: usersSeeded, ads: adsSeeded };
    },
  }),

  getBanner: defineAction({
    description:
      "Returns ONE store's banner settings (store id, name, tagline, theme, logo choice and custom logo URL). Each store has its own banner, kept on its store record.",
    request: z.object({ storeId: storeIdSchema }),
    response: z.object({ banner: bannerShape }),
    async handler(ctx, args) {
      const store = await loadStore(ctx, args.storeId);
      if (!store) throw new Error("Loja não encontrada.");
      let customUrl: string | null = null;
      if (store.customLogoKey) {
        try {
          customUrl = await ctx.blobs.getUrl(store.customLogoKey);
        } catch {
          customUrl = null;
        }
      }
      return {
        banner: {
          store_id: store.id,
          store_name: store.name,
          tagline: store.tagline,
          theme: store.theme,
          logo: store.logo,
          custom_logo_url: customUrl,
        },
      };
    },
  }),

  updateBanner: defineAction({
    description:
      "Updates ONE store's swappable banner: store name, tagline, color theme and which logo to show.",
    request: z.object({
      storeId: storeIdSchema,
      storeName: z.string().trim().min(1).max(60),
      tagline: z.string().trim().max(80),
      theme: bannerThemeEnum,
      logo: bannerLogoEnum,
    }),
    response: z.object({ ok: z.literal(true) }),
    async handler(ctx, args): Promise<{ ok: true }> {
      await saveStore(ctx, args.storeId, {
        name: args.storeName,
        tagline: args.tagline,
        theme: args.theme,
        logo: args.logo,
      });
      await persistMockQuiet(ctx);
      ctx.invalidateQueries();
      return { ok: true };
    },
  }),

  uploadBannerLogo: defineAction({
    description:
      "Uploads a custom logo image for ONE store's banner and makes it the active logo of that store. MOCK flow, kept as it is while mock_enabled is on: the front picks the file and sends it here, and the server stores it. In the REAL deployment (mock off) the rule inverts — the front never pushes files: the backend serves the assets and the front only caches them for the session (see the Integração screen).",
    request: z.object({
      storeId: storeIdSchema,
      dataBase64: z.string().min(1),
      mimeType: z.string().min(1).max(60),
    }),
    response: z.object({ ok: z.literal(true) }),
    async handler(ctx, args): Promise<{ ok: true }> {
      if (
        args.mimeType !== "image/jpeg" &&
        args.mimeType !== "image/png" &&
        args.mimeType !== "image/webp"
      ) {
        throw new Error("Use uma imagem JPG, PNG ou WebP para o logo.");
      }
      const bytes = Buffer.from(args.dataBase64, "base64");
      if (bytes.length === 0 || bytes.length > 3_000_000) {
        throw new Error("Imagem muito grande. Use um logo de até 3 MB.");
      }
      const key = `banner/logo-custom-${args.storeId}`;
      await ctx.blobs.put(key, bytes, { contentType: args.mimeType });
      await saveStore(ctx, args.storeId, {
        logo: "personalizado",
        customLogoKey: key,
      });
      // The mock saves everything as JSON text — the logo included:
      // its base64 goes INTO the mock document (mock-json.ts), so the
      // image travels inside the same text file as all the data.
      try {
        await recordMockLogo(ctx, args.storeId, args.mimeType, args.dataBase64);
      } catch {
        // The snapshot is rebuilt on the next read; the upload stands.
      }
      ctx.invalidateQueries();
      return { ok: true };
    },
  }),

  getSettings: defineAction({
    description:
      "Returns the app settings shown on the settings page: which field the cadastro page starts focused on, the admin appearance (branco or preto), the ads' visual identity — a single HTML model (enabled flag, the HTML itself, with frete/envio/garantia/pagamento written inside it, and its version) — the sales-fee percentage the Relatórios sales report uses to compute the real gain of sold ads (default 17), the pagination config (pagination.page_size: items per page of the home screen's ads cards list — 10, 20 or 50 — pagination.price_page_size: the price-analysis list's OWN separate page size — 5, 10 or 15 — pagination.report_page_size: the reports list's OWN separate page size — 10, 20 or 50 — and pagination.republish_page_size: the bulk-republish queue's OWN separate page size — 10, 20 or 50, also the batch size of each republication round; the four sizes are separate settings, edited together in the Paginações section of Configurações; the front asks for one page at a time with offset/limit), and the function limits OF THE STORE named by storeId (photos per ad as configured for the store, the admin's photo ceiling of 2–50, and the vision-AI minimum score) — each store has its own; without a storeId the built-in defaults are served.",
    request: z.object({ storeId: storeIdSchema.optional() }),
    response: z.object({
      settings: z.object({
        cadastro_start_field: cadastroStartFieldEnum,
        appearance: appearanceEnum,
        ad_template: z.object({
          enabled: z.boolean(),
          html: z.string(),
          version: z.number(),
        }),
        sales_fee_percent: z.number(),
        photo_limit_per_ad: z.number(),
        photo_limit_max: z.number(),
        ai_confidence_threshold: z.number(),
        pagination: z.object({
          page_size: z.number(),
          price_page_size: z.number(),
          report_page_size: z.number(),
          republish_page_size: z.number(),
        }),
      }),
    }),
    async handler(ctx, args) {
      const db = ctx.db<typeof schema>();
      const rows = await db
        .select()
        .from(schema.appSettings)
        .where(eq(schema.appSettings.id, 1))
        .limit(1);
      const row = rows[0];
      // The function limits belong to the store, not to the global row:
      // each store's super user works under his own released limits.
      const store = args.storeId ? await loadStore(ctx, args.storeId) : null;
      return {
        settings: {
          cadastro_start_field: row?.cadastroStartField ?? "fotos",
          appearance: row?.appearance ?? "branco",
          ad_template: {
            enabled: row?.adTemplateEnabled ?? DEFAULT_AD_TEMPLATE.enabled,
            html: row?.adTemplateHtml ?? DEFAULT_AD_TEMPLATE.html,
            version: row?.adTemplateVersion ?? 1,
          },
          sales_fee_percent: row?.salesFeePercent ?? 17,
          photo_limit_per_ad: store?.photo_limit_per_ad ?? 50,
          photo_limit_max: store?.photo_limit_max ?? 50,
          ai_confidence_threshold: store?.ai_confidence_threshold ?? 0.65,
          pagination: {
            page_size: (PAGE_SIZES as readonly number[]).includes(
              row?.pageSize ?? 10,
            )
              ? (row?.pageSize ?? 10)
              : 10,
            price_page_size: (PRICE_PAGE_SIZES as readonly number[]).includes(
              row?.pricePageSize ?? 10,
            )
              ? (row?.pricePageSize ?? 10)
              : 10,
            report_page_size: (PAGE_SIZES as readonly number[]).includes(
              row?.reportPageSize ?? 10,
            )
              ? (row?.reportPageSize ?? 10)
              : 10,
            republish_page_size: (PAGE_SIZES as readonly number[]).includes(
              row?.republishPageSize ?? 10,
            )
              ? (row?.republishPageSize ?? 10)
              : 10,
          },
        },
      };
    },
  }),

  updateSettings: defineAction({
    description:
      "Updates the app settings: which field the cadastro page starts focused on (fotos, codigo_barras or sku), the admin appearance (branco or preto), the ads' visual identity (the enabled/disabled switch and the single HTML model), and/or the sales-fee percentage used by the Relatórios sales report, and/or the four SEPARATE pagination sizes (pageSize: the home screen's ads cards list — 10, 20 or 50; pricePageSize: the price-analysis list's own — 5, 10 or 15; reportPageSize: the reports list's own — 10, 20 or 50; republishPageSize: the bulk-republish queue's own — 10, 20 or 50, also the batch size of each republication round). The response carries the BACKEND's validation of the identity: template_changed says whether this save changed the identity, and template_version is the version now in force. Any save touching the identity (HTML or switch) bumps the version — MVP mock: the backend always reports a change on an identity save; the real backend will compare for real. Published ads keep the version and switch state they were published with, so listAds flags them as template_outdated. The function limits are PER STORE: they are only saved when a storeId is sent, and land on that store's own row. photoLimitMax is the platform admin's ceiling for the photo count (2–50); photoLimitPerAd is the store's configured limit and is clamped to that ceiling — lowering the ceiling lowers the configured limit with it. Only the fields sent are changed.",
    request: z.object({
      storeId: storeIdSchema.optional(),
      cadastroStartField: cadastroStartFieldEnum.optional(),
      appearance: appearanceEnum.optional(),
      adTemplateEnabled: z.boolean().optional(),
      adTemplateHtml: z.string().max(6000).optional(),
      pageSize: pageSizeEnum.optional(),
      pricePageSize: pricePageSizeEnum.optional(),
      reportPageSize: pageSizeEnum.optional(),
      republishPageSize: pageSizeEnum.optional(),
      salesFeePercent: z.number().min(0).max(90).optional(),
      photoLimitPerAd: z.number().int().min(2).max(50).optional(),
      photoLimitMax: z.number().int().min(2).max(50).optional(),
      aiConfidenceThreshold: z.number().min(0.5).max(0.95).optional(),
    }),
    response: updateSettingsResponse,
    async handler(
      ctx,
      args,
    ): Promise<z.infer<typeof updateSettingsResponse>> {
      const db = ctx.db<typeof schema>();
      // Function limits are per store: with a storeId they land on that
      // store's own row — the limits released to its super user — and
      // never touch the other store. Without a storeId they keep the
      // legacy global behavior below.
      if (
        args.storeId &&
        (args.photoLimitPerAd !== undefined ||
          args.photoLimitMax !== undefined ||
          args.aiConfidenceThreshold !== undefined)
      ) {
        const store = await loadStore(ctx, args.storeId);
        if (!store) throw new Error("Loja não encontrada.");
        // The admin's ceiling rules the photo count: the configured
        // limit never sits above it, and lowering the ceiling drags
        // the configured limit down with it.
        const ceiling = args.photoLimitMax ?? store.photo_limit_max;
        const configured = Math.min(
          args.photoLimitPerAd ?? store.photo_limit_per_ad,
          ceiling,
        );
        await saveStore(ctx, args.storeId, {
          ...(args.photoLimitPerAd !== undefined ||
          args.photoLimitMax !== undefined
            ? { photoLimitPerAd: configured, photoLimitMax: ceiling }
            : {}),
          ...(args.aiConfidenceThreshold !== undefined
            ? { aiConfidenceThreshold: args.aiConfidenceThreshold }
            : {}),
        });
      }
      const touchesGlobal =
        !args.storeId ||
        args.cadastroStartField !== undefined ||
        args.appearance !== undefined ||
        args.adTemplateEnabled !== undefined ||
        args.adTemplateHtml !== undefined ||
        args.pageSize !== undefined ||
        args.pricePageSize !== undefined ||
        args.reportPageSize !== undefined ||
        args.republishPageSize !== undefined ||
        args.salesFeePercent !== undefined;
      // Whether this save touches the visual identity at all (the HTML
      // or the enabled/disabled switch). The backend validates whether
      // the identity changed — MVP mock: an identity save ALWAYS
      // reports a change (template_changed: true) and bumps the
      // version; the real backend will do the actual comparison.
      const touchesIdentity =
        args.adTemplateEnabled !== undefined ||
        args.adTemplateHtml !== undefined;
      const templateChanged = touchesIdentity;
      if (!touchesGlobal) {
        const current = await currentTemplateState(ctx);
        await persistMockQuiet(ctx);
        ctx.invalidateQueries();
        return {
          ok: true,
          template_changed: false,
          template_version: current.version,
        };
      }
      const existing = await db
        .select()
        .from(schema.appSettings)
        .where(eq(schema.appSettings.id, 1))
        .limit(1);
      let newVersion: number;
      if (existing.length === 0) {
        // First save ever: an identity save already counts as a new
        // version of the model (mock validation: always a change).
        newVersion = templateChanged ? 2 : 1;
        await db.insert(schema.appSettings).values({
          id: 1,
          cadastroStartField: args.cadastroStartField ?? "fotos",
          appearance: args.appearance ?? "branco",
          adTemplateEnabled:
            args.adTemplateEnabled ?? DEFAULT_AD_TEMPLATE.enabled,
          adTemplateHtml: args.adTemplateHtml ?? null,
          adTemplateVersion: newVersion,
          pageSize: args.pageSize ?? 10,
          pricePageSize: args.pricePageSize ?? 10,
          reportPageSize: args.reportPageSize ?? 10,
          republishPageSize: args.republishPageSize ?? 10,
          salesFeePercent: args.salesFeePercent ?? 17,
          photoLimitPerAd: args.photoLimitPerAd ?? 50,
          aiConfidenceThreshold: args.aiConfidenceThreshold ?? 0.65,
          updatedAt: new Date(),
        });
      } else {
        const currentRow = existing[0];
        // An identity save bumps the model's version (mock validation
        // above): ads already published keep the version AND the
        // switch state they were published with, so listAds flags
        // them as carrying a different, older identity.
        newVersion =
          (currentRow?.adTemplateVersion ?? 1) + (templateChanged ? 1 : 0);
        await db
          .update(schema.appSettings)
          .set({
            ...(args.cadastroStartField
              ? { cadastroStartField: args.cadastroStartField }
              : {}),
            ...(args.appearance ? { appearance: args.appearance } : {}),
            ...(args.adTemplateEnabled !== undefined
              ? { adTemplateEnabled: args.adTemplateEnabled }
              : {}),
            ...(args.adTemplateHtml !== undefined
              ? { adTemplateHtml: args.adTemplateHtml }
              : {}),
            ...(templateChanged
              ? { adTemplateVersion: newVersion }
              : {}),
            ...(args.pageSize !== undefined
              ? { pageSize: args.pageSize }
              : {}),
            ...(args.pricePageSize !== undefined
              ? { pricePageSize: args.pricePageSize }
              : {}),
            ...(args.reportPageSize !== undefined
              ? { reportPageSize: args.reportPageSize }
              : {}),
            ...(args.republishPageSize !== undefined
              ? { republishPageSize: args.republishPageSize }
              : {}),
            ...(args.salesFeePercent !== undefined
              ? { salesFeePercent: args.salesFeePercent }
              : {}),
            ...(args.photoLimitPerAd !== undefined
              ? { photoLimitPerAd: args.photoLimitPerAd }
              : {}),
            ...(args.aiConfidenceThreshold !== undefined
              ? { aiConfidenceThreshold: args.aiConfidenceThreshold }
              : {}),
            updatedAt: new Date(),
          })
          .where(eq(schema.appSettings.id, 1));
      }
      await persistMockQuiet(ctx);
      ctx.invalidateQueries();
      return {
        ok: true,
        template_changed: templateChanged,
        template_version: newVersion,
      };
    },
  }),

  getIntegration: defineAction({
    description:
      "Returns the ENVIRONMENT config, held on the server (the export's isMockEnabled / apiEndpoint variables): mock_enabled — true while the whole tool runs on the mock — api_endpoint, the real backend's base URL, mock_endpoint, the MOCK's own base URL (a fictitious endpoint, localhost by default), and base_url, the URL every call actually uses right now (the mock's while the mock is on, the real one when off — switching modes is only swapping the base URL). The client reads this only to label the mode and gate the mock data screens; every validation stays server-side, because the front-end is an insecure environment.",
    request: z.object({}),
    response: z.object({
      mock_enabled: z.boolean(),
      api_endpoint: z.string().nullable(),
      mock_endpoint: z.string(),
      base_url: z.string().nullable(),
    }),
    async handler(ctx) {
      const config = await loadIntegration(ctx);
      return {
        mock_enabled: config.mockEnabled,
        api_endpoint: config.apiEndpoint,
        mock_endpoint: config.mockEndpoint,
        base_url: config.baseUrl,
      };
    },
  }),

  updateIntegration: defineAction({
    description:
      "Saves the ENVIRONMENT config (platform admin, on the Integração screen): mockEnabled is the isMockEnabled switch — ON points every call at the mock's base URL (the fictitious endpoint); OFF points them at the real backend — apiEndpoint is the real backend's base URL and mockEndpoint is the mock endpoint's base URL (http/https; empty clears the field, and the mock falls back to its localhost default). Only the fields sent are changed.",
    request: z.object({
      mockEnabled: z.boolean().optional(),
      apiEndpoint: z.string().trim().max(300).nullable().optional(),
      mockEndpoint: z.string().trim().max(300).nullable().optional(),
    }),
    response: z.object({
      ok: z.literal(true),
      mock_enabled: z.boolean(),
      api_endpoint: z.string().nullable(),
      mock_endpoint: z.string(),
      base_url: z.string().nullable(),
    }),
    async handler(ctx, args) {
      const endpoint = parseBaseUrl(args.apiEndpoint);
      const mockEndpoint = parseBaseUrl(args.mockEndpoint);
      const db = ctx.db<typeof schema>();
      const existing = await db
        .select()
        .from(schema.appSettings)
        .where(eq(schema.appSettings.id, 1))
        .limit(1);
      if (existing.length === 0) {
        await db.insert(schema.appSettings).values({
          id: 1,
          mockEnabled: args.mockEnabled ?? true,
          apiEndpoint: endpoint ?? null,
          mockEndpoint: mockEndpoint ?? null,
          updatedAt: new Date(),
        });
      } else {
        await db
          .update(schema.appSettings)
          .set({
            ...(args.mockEnabled !== undefined
              ? { mockEnabled: args.mockEnabled }
              : {}),
            ...(endpoint !== undefined ? { apiEndpoint: endpoint } : {}),
            ...(mockEndpoint !== undefined
              ? { mockEndpoint: mockEndpoint }
              : {}),
            updatedAt: new Date(),
          })
          .where(eq(schema.appSettings.id, 1));
      }
      const config = await loadIntegration(ctx);
      await persistMockQuiet(ctx);
      ctx.invalidateQueries();
      return {
        ok: true as const,
        mock_enabled: config.mockEnabled,
        api_endpoint: config.apiEndpoint,
        mock_endpoint: config.mockEndpoint,
        base_url: config.baseUrl,
      };
    },
  }),

  integrationHandshake: defineAction({
    description:
      "Runs the security dialogue with whichever base URL is active and reports each step. The dialogue: (1) on page open, the antiforgery token is requested from the backend's bootstrap endpoint (GET {baseUrl}/antiforgery/token) — the token arrives with its revalidator (the antiforgery cookie) and is NEVER saved in the browser, so an XSS has no stored token to steal; (2) the token is revalidated (POST {baseUrl}/antiforgery/validate) sending the token in the X-XSRF-TOKEN header; (3) every call then carries BOTH the Authorization: Bearer token (who the user is) and the antiforgery header (that the request really comes from the user's own page — anti-CSRF). With the mock ON the base URL is the mock's own fictitious endpoint and the three steps are answered by that mock endpoint; with it OFF they run for real, server-to-server, against the real endpoint — tokens never touch the client either way.",
    request: z.object({}),
    response: z.object({
      mode: z.enum(["mock", "real"]),
      steps: z.array(
        z.object({
          key: z.string(),
          label: z.string(),
          status: z.enum(["ok", "mock", "falhou", "pulado"]),
          detail: z.string(),
        }),
      ),
    }),
    async handler(ctx) {
      const config = await loadIntegration(ctx);
      if (config.mockEnabled) {
        const mockBase = config.mockEndpoint;
        return {
          mode: "mock" as const,
          steps: [
            {
              key: "antiforgery",
              label: "Pedir o token antiforgery (abertura da página)",
              status: "mock" as const,
              detail: `GET ${mockBase}/antiforgery/token respondido pelo endpoint fictício do mock: token + revalidador (cookie) emitidos, nada salvo no navegador. No mock o antiforgery pode ficar DESABILITADO ou responder sempre o MESMO token — não tem problema: ele só entra para valer no backend real.`,
            },
            {
              key: "revalidar",
              label: "Revalidar o token antiforgery",
              status: "mock" as const,
              detail: `POST ${mockBase}/antiforgery/validate com o header X-XSRF-TOKEN — o endpoint do mock confirma que a requisição é do próprio usuário (com o antiforgery desabilitado ou de token fixo, esta etapa é só uma formalidade do mock).`,
            },
            {
              key: "bearer",
              label: "Chamadas com Bearer + antiforgery",
              status: "mock" as const,
              detail: `Toda chamada vai para a base URL do mock (${mockBase}) com Authorization: Bearer <token de login> e X-XSRF-TOKEN <antiforgery> — e atrás desse endpoint o mock salva tudo num único JSON em modo texto, imagens em base64 dentro do próprio JSON.`,
            },
          ],
        };
      }
      const base = config.apiEndpoint;
      if (!base) {
        return {
          mode: "real" as const,
          steps: [
            {
              key: "antiforgery",
              label: "Pedir o token antiforgery (abertura da página)",
              status: "falhou" as const,
              detail:
                "Nenhum endpoint configurado: salve a URL do backend real para o diálogo poder acontecer.",
            },
            {
              key: "revalidar",
              label: "Revalidar o token antiforgery",
              status: "pulado" as const,
              detail: "Sem a primeira etapa, não há token para revalidar.",
            },
            {
              key: "bearer",
              label: "Chamadas com Bearer + antiforgery",
              status: "pulado" as const,
              detail: "Sem a primeira etapa, não há diálogo para testar.",
            },
          ],
        };
      }
      // Step 1 — bootstrap: ask the real backend for the antiforgery
      // token. Server-to-server: the token and its revalidator cookie
      // never reach the browser.
      let token: string | null = null;
      let cookie: string | null = null;
      // The antiforgery is OPTIONAL in this dialogue: the backend may
      // leave it disabled (no /antiforgery/token endpoint at all) or
      // answer always the same fixed token — both are accepted, and
      // the dialogue then runs on the Bearer alone.
      let antiforgeryDisabled = false;
      let step1: { status: "ok" | "falhou" | "pulado"; detail: string };
      try {
        const res = await fetchWithTimeout(`${base}/antiforgery/token`);
        cookie = res.headers.get("set-cookie");
        if (res.status === 404) {
          antiforgeryDisabled = true;
          step1 = {
            status: "pulado",
            detail:
              "GET /antiforgery/token respondeu 404: o antiforgery está DESABILITADO nesse backend — sem problema, o diálogo segue só com o Bearer.",
          };
        } else if (!res.ok) {
          step1 = {
            status: "falhou",
            detail: `GET /antiforgery/token respondeu HTTP ${res.status} — o backend real precisa expor esse endpoint de abertura (ou deixá-lo de fora de propósito, com o antiforgery desabilitado).`,
          };
        } else {
          const body: unknown = await res.json().catch(() => null);
          if (
            body &&
            typeof body === "object" &&
            "token" in body &&
            typeof (body as { token: unknown }).token === "string"
          ) {
            token = (body as { token: string }).token;
          }
          step1 =
            token || cookie
              ? {
                  status: "ok",
                  detail: `Token antiforgery recebido do backend${cookie ? " com o revalidador (cookie)" : ""} — guardado só no servidor, nada no navegador. Se o backend responde sempre o mesmo token fixo, ele é aceito do mesmo jeito.`,
                }
              : {
                  status: "falhou",
                  detail:
                    "O endpoint respondeu, mas sem token no corpo nem cookie revalidador — confira o formato do /antiforgery/token (ou desabilite o antiforgery no backend: sem o endpoint, esta etapa é pulada sem erro).",
                };
        }
      } catch (error) {
        step1 = {
          status: "falhou",
          detail: `Não deu para alcançar ${base}: ${error instanceof Error ? error.message : "erro de rede"}.`,
        };
      }
      // Step 2 — revalidate the token the way a real call would: the
      // antiforgery header (and the revalidator cookie) go back, the
      // backend says whether the request is really the user's.
      let step2: { status: "ok" | "falhou" | "pulado"; detail: string };
      if (antiforgeryDisabled) {
        step2 = {
          status: "pulado",
          detail:
            "Antiforgery desabilitado no backend: não há token para revalidar — a proteção das chamadas fica só com o Bearer.",
        };
      } else if (step1.status !== "ok") {
        step2 = {
          status: "pulado",
          detail: "Sem token da primeira etapa, não há o que revalidar.",
        };
      } else {
        try {
          const res = await fetchWithTimeout(`${base}/antiforgery/validate`, {
            method: "POST",
            headers: {
              ...(token ? { "X-XSRF-TOKEN": token } : {}),
              ...(cookie ? { Cookie: cookie } : {}),
            },
          });
          step2 = res.ok
            ? {
                status: "ok",
                detail:
                  "POST /antiforgery/validate aceitou o token: a requisição foi reconhecida como vinda da página do próprio usuário (anti-CSRF).",
              }
            : {
                status: "falhou",
                detail: `POST /antiforgery/validate respondeu HTTP ${res.status} — o backend não aceitou o token antiforgery.`,
              };
        } catch (error) {
          step2 = {
            status: "falhou",
            detail: `A revalidação não alcançou o backend: ${error instanceof Error ? error.message : "erro de rede"}.`,
          };
        }
      }
      return {
        mode: "real" as const,
        steps: [
          { key: "antiforgery", label: "Pedir o token antiforgery (abertura da página)", ...step1 },
          { key: "revalidar", label: "Revalidar o token antiforgery", ...step2 },
          {
            key: "bearer",
            label: "Chamadas com Bearer + antiforgery",
            status: "pulado" as const,
            detail: antiforgeryDisabled
              ? "O Bearer nasce no login (no sistema real, o Keycloak) — sem um usuário logado no backend real não há Bearer para testar aqui; como o antiforgery está desabilitado nesse backend, as chamadas de dados levariam só o Authorization: Bearer."
              : "O Bearer nasce no login (no sistema real, o Keycloak) — sem um usuário logado no backend real não há Bearer para testar aqui; as chamadas de dados levariam Authorization: Bearer + X-XSRF-TOKEN juntos.",
          },
        ],
      };
    },
  }),

  getMockDocument: defineAction({
    description:
      "Returns the MOCK'S SAVE FILE: the entire mock state as ONE JSON text — configurações, lojas, usuários com as flags (liberações), CREDENCIAIS com o hash de senha de cada usuário, solicitações de credencial, anúncios, os catálogos de referência e os padrões embutidos — with every image the mock saves (the stores' custom banner logos) embedded in that same text as base64. Every mutation re-saves the document, and this read rebuilds and re-saves it too, so what is returned is always the mock's current file. Behind the mock's fictitious endpoint this JSON text is the only storage; in the exported system it is the mock server's .json file.",
    request: z.object({}),
    response: z.object({
      json: z.string(),
      atualizado_em: z.string(),
      tamanho_bytes: z.number(),
      base_url_mock: z.string(),
      contagens: z.object({
        lojas: z.number(),
        usuarios: z.number(),
        credenciais: z.number(),
        anuncios: z.number(),
        solicitacoes: z.number(),
        catalogos: z.number(),
        imagens_base64: z.number(),
      }),
    }),
    async handler(ctx) {
      await ensureCredentials(ctx);
      const doc = await persistMock(ctx);
      const json = JSON.stringify(doc, null, 2);
      const config = await loadIntegration(ctx);
      return {
        json,
        atualizado_em: doc.atualizado_em,
        tamanho_bytes: new TextEncoder().encode(json).length,
        base_url_mock: config.mockEndpoint,
        contagens: mockCounts(doc),
      };
    },
  }),

  importMockDocument: defineAction({
    description:
      "Imports a mock JSON document (the same text getMockDocument returns) and REPLACES the whole mock state with it: stores, users and releases, credential requests, ads and settings are rewritten from the JSON, and each base64 logo inside it is decoded back into blob storage so the banners render again. The imported document is then re-saved, normalized, as the mock's file. Platform admin only, on the Integração screen — this is a full restore of the mock, not a merge.",
    request: z.object({
      json: z.string().min(2).max(20_000_000),
    }),
    response: z.object({
      ok: z.literal(true),
      contagens: z.object({
        lojas: z.number(),
        usuarios: z.number(),
        credenciais: z.number(),
        anuncios: z.number(),
        solicitacoes: z.number(),
        catalogos: z.number(),
        imagens_base64: z.number(),
      }),
    }),
    async handler(ctx, args) {
      let parsed: unknown;
      try {
        parsed = JSON.parse(args.json);
      } catch {
        throw new Error("O texto colado não é um JSON válido. Confira e tente de novo.");
      }
      const doc = parseMockDocument(parsed);
      const contagens = await applyMockDocument(ctx, doc);
      ctx.invalidateQueries();
      return { ok: true as const, contagens };
    },
  }),

  getStores: defineAction({
    description:
      "Returns the platform's stores with their banner data, the username of each store's super user of control (manager_username — the single person who makes the releases in that store), and the usernames registered in each store. The platform admin uses it on the Lojas screen; the login uses the member lists to know which store(s) a user belongs to.",
    request: z.object({}),
    response: z.object({
      stores: z.array(
        z.object({
          id: z.string(),
          name: z.string(),
          tagline: z.string(),
          theme: bannerThemeEnum,
          logo: bannerLogoEnum,
          custom_logo_url: z.string().nullable(),
          manager_username: z.string(),
          manager_email: z.string().nullable(),
          manager_disabled: z.boolean(),
          active: z.boolean(),
          inactive_reason: z.string().nullable(),
          members: z.array(z.string()),
          user_count: z.number(),
          user_limit: z.number(),
        }),
      ),
    }),
    async handler(ctx) {
      const db = ctx.db<typeof schema>();
      const stores = await loadStores(ctx);
      const rows = await db.select().from(schema.userPermissions);
      const out = [];
      for (const store of stores) {
        let customUrl: string | null = null;
        if (store.customLogoKey) {
          try {
            customUrl = await ctx.blobs.getUrl(store.customLogoKey);
          } catch {
            customUrl = null;
          }
        }
        const users = registeredStoreUsers(store.id, rows);
        out.push({
          id: store.id,
          name: store.name,
          tagline: store.tagline,
          theme: store.theme,
          logo: store.logo,
          custom_logo_url: customUrl,
          manager_username: store.manager_username,
          manager_email: store.manager_email,
          manager_disabled: store.manager_disabled,
          active: store.active,
          inactive_reason: store.inactive_reason,
          members: users.map((u) => u.username),
          user_count: users.length,
          user_limit: MAX_USERS_PER_STORE,
        });
      }
      return { stores: out };
    },
  }),

  getUserPermissions: defineAction({
    description:
      "Returns the per-user permissions of every registered user of ONE store: what each one may EDIT and do — register ads, publish, change prices, edit the visual identity, the banner, the reports margin, the photo count per ad, the vision-AI accuracy index, validate prices (the Análise de preços button) and see the reports (the Relatórios button and page, with its paginated list and PDF/Excel export). Seeing the ads is NOT a permission: every user sees them, it is the minimum of the tool. Users without a saved row get their per-store defaults (União: jordao no editing release, otavio — its super user — register/list/publish and reports; Istranhu: douglas — its super user — banner and reports, joao nothing). Also returns the store's user limit (user_limit) and how many users the store has (total_users).",
    request: z.object({ storeId: storeIdSchema }),
    response: z.object({
      users: z.array(
        z.object({
          username: z.string(),
          email: z.string().nullable(),
          create_ads: z.boolean(),
          publish_ads: z.boolean(),
          change_price: z.boolean(),
          edit_identity: z.boolean(),
          edit_banner: z.boolean(),
          edit_margin: z.boolean(),
          edit_photo_limit: z.boolean(),
          edit_ai_threshold: z.boolean(),
          validate_price: z.boolean(),
          view_reports: z.boolean(),
        }),
      ),
      user_limit: z.number(),
      total_users: z.number(),
    }),
    async handler(ctx, args) {
      const db = ctx.db<typeof schema>();
      const rows = await db.select().from(schema.userPermissions);
      const users = registeredStoreUsers(args.storeId, rows);
      return {
        users,
        user_limit: MAX_USERS_PER_STORE,
        total_users: users.length,
      };
    },
  }),

  createUser: defineAction({
    description:
      "Registers a new user in ONE store, as done by that store's super user. The username is normalized to lowercase; an e-mail is REQUIRED in every registration. The user starts with no editing release — seeing the ads is for everyone — and the super user releases the editing functions per user. A password is GENERATED for him: in mock mode it is a tiny 3-character password whose HASH is stored as his credential (and travels into the mock JSON) and whose plain text is returned ONCE in senha_gerada, only so the screen can show it temporarily — nothing is sent anywhere; in real mode senha_gerada is null and the backend endpoint generates and delivers it. Usernames are unique across the whole tool (like an e-mail): fails when the name is taken in this store OR in any other store (the person must pick another name), when it is the platform admin's, and when the store's user limit (10) has been reached.",
    request: z.object({
      storeId: storeIdSchema,
      username: z
        .string()
        .trim()
        .min(3, "O usuário precisa de pelo menos 3 caracteres.")
        .max(30, "O usuário pode ter no máximo 30 caracteres."),
      email: z
        .string()
        .trim()
        .min(3, "O e-mail do usuário é obrigatório.")
        .max(120)
        .email("Digite um e-mail válido para o usuário."),
    }),
    response: z.object({
      ok: z.literal(true),
      username: z.string(),
      senha_gerada: z.string().nullable(),
    }),
    async handler(
      ctx,
      args,
    ): Promise<{ ok: true; username: string; senha_gerada: string | null }> {
      const username = args.username.toLowerCase();
      if (!/^[a-z0-9._-]+$/.test(username)) {
        throw new Error(
          "Use só letras, números, ponto, hífen ou underline no nome do usuário.",
        );
      }
      if (username === "admin") {
        throw new Error("“admin” é o nome do administrador — escolha outro.");
      }
      const db = ctx.db<typeof schema>();
      const rows = await db.select().from(schema.userPermissions);
      const users = registeredStoreUsers(args.storeId, rows);
      if (users.some((u) => u.username === username)) {
        throw new Error(
          `O usuário “${username}” já está cadastrado nesta conta — esse usuário não pode ser utilizado. Escolha outro nome.`,
        );
      }
      if (await usernameTakenElsewhere(ctx, rows, args.storeId, username)) {
        throw new Error(
          `O usuário “${username}” já existe em outra conta da ferramenta — esse usuário não pode ser utilizado. Usuário é único, como um e-mail: escolha outro nome.`,
        );
      }
      if (users.length >= MAX_USERS_PER_STORE) {
        throw new Error(
          `Limite de ${MAX_USERS_PER_STORE} usuários atingido nesta loja.`,
        );
      }
      await db.insert(schema.userPermissions).values({
        storeId: args.storeId,
        username,
        email: args.email.toLowerCase(),
        ...permissionColumns(NEW_USER_DEFAULTS),
        updatedAt: new Date(),
      });
      // His own credential is born with him: a generated password.
      // Mock: generated here, hash stored, plain text returned once
      // for the temporary on-screen notice. Real mode: the endpoint
      // generates and delivers it — nothing is generated locally.
      const config = await loadIntegration(ctx);
      let senhaGerada: string | null = null;
      if (config.mockEnabled) {
        senhaGerada = generateMockPassword();
        await setCredentialPassword(ctx, username, args.storeId, senhaGerada);
      }
      await persistMockQuiet(ctx);
      ctx.invalidateQueries();
      return { ok: true, username, senha_gerada: senhaGerada };
    },
  }),

  updateUserPermissions: defineAction({
    description:
      "Releases or revokes one registered user's permissions in ONE store: register ads, publish, change prices, edit the visual identity, the banner, the reports margin, the photo count per ad, the vision-AI accuracy index, validate prices and see the reports. (Seeing the ads is not releasable — every user sees them.) The platform admin makes these releases ONLY for the store's super user of control; the super user makes them for the store's users. Only the fields sent are changed; the user's row is created from their defaults on first save. Cascade: revoking a function from the store's super user also revokes it from every other user of that store (the releases he made only stand while he holds the function himself).",
    request: z.object({
      storeId: storeIdSchema,
      username: z.string().trim().min(1).max(30),
      createAds: z.boolean().optional(),
      publishAds: z.boolean().optional(),
      changePrice: z.boolean().optional(),
      editIdentity: z.boolean().optional(),
      editBanner: z.boolean().optional(),
      editMargin: z.boolean().optional(),
      editPhotoLimit: z.boolean().optional(),
      editAiThreshold: z.boolean().optional(),
      validatePrice: z.boolean().optional(),
      viewReports: z.boolean().optional(),
    }),
    response: z.object({ ok: z.literal(true) }),
    async handler(ctx, args): Promise<{ ok: true }> {
      const db = ctx.db<typeof schema>();
      const allRows = await db.select().from(schema.userPermissions);
      const existing = allRows.filter(
        (r) => r.storeId === args.storeId && r.username === args.username,
      );
      const d =
        PERMISSION_DEFAULTS[args.storeId]?.[args.username] ??
        NEW_USER_DEFAULTS;
      if (existing.length === 0) {
        // First save: the row is born from the user's defaults, with
        // the fields this call sent already applied.
        const merged: PermissionSet = {
          create_ads: args.createAds ?? d.create_ads,
          publish_ads: args.publishAds ?? d.publish_ads,
          change_price: args.changePrice ?? d.change_price,
          edit_identity: args.editIdentity ?? d.edit_identity,
          edit_banner: args.editBanner ?? d.edit_banner,
          edit_margin: args.editMargin ?? d.edit_margin,
          edit_photo_limit: args.editPhotoLimit ?? d.edit_photo_limit,
          edit_ai_threshold: args.editAiThreshold ?? d.edit_ai_threshold,
          validate_price: args.validatePrice ?? d.validate_price,
          view_reports: args.viewReports ?? d.view_reports,
        };
        await db.insert(schema.userPermissions).values({
          storeId: args.storeId,
          username: args.username,
          ...permissionColumns(merged),
          updatedAt: new Date(),
        });
      } else {
        await db
          .update(schema.userPermissions)
          .set({
            ...(args.createAds !== undefined
              ? { createAds: args.createAds }
              : {}),
            ...(args.publishAds !== undefined
              ? { publishAds: args.publishAds }
              : {}),
            ...(args.changePrice !== undefined
              ? { changePrice: args.changePrice }
              : {}),
            ...(args.editIdentity !== undefined
              ? { editIdentity: args.editIdentity }
              : {}),
            ...(args.editBanner !== undefined
              ? { editBanner: args.editBanner }
              : {}),
            ...(args.editMargin !== undefined
              ? { editMargin: args.editMargin }
              : {}),
            ...(args.editPhotoLimit !== undefined
              ? { editPhotoLimit: args.editPhotoLimit }
              : {}),
            ...(args.editAiThreshold !== undefined
              ? { editAiThreshold: args.editAiThreshold }
              : {}),
            ...(args.validatePrice !== undefined
              ? { validatePrice: args.validatePrice }
              : {}),
            ...(args.viewReports !== undefined
              ? { viewReports: args.viewReports }
              : {}),
            updatedAt: new Date(),
          })
          .where(
            and(
              eq(schema.userPermissions.storeId, args.storeId),
              eq(schema.userPermissions.username, args.username),
            ),
          );
      }

      // Cascade: the target is this store's super user of control and a
      // function was just revoked from him — every release he made of
      // that function inside the store falls with it, because a user
      // only holds what the super user released AND the super user only
      // releases what he himself holds.
      const stores = await loadStores(ctx);
      const store = stores.find((s) => s.id === args.storeId);
      if (store && args.username === store.manager_username) {
        const fields = [
          { arg: "createAds", snake: "create_ads" },
          { arg: "publishAds", snake: "publish_ads" },
          { arg: "changePrice", snake: "change_price" },
          { arg: "editIdentity", snake: "edit_identity" },
          { arg: "editBanner", snake: "edit_banner" },
          { arg: "editMargin", snake: "edit_margin" },
          { arg: "editPhotoLimit", snake: "edit_photo_limit" },
          { arg: "editAiThreshold", snake: "edit_ai_threshold" },
          { arg: "validatePrice", snake: "validate_price" },
          { arg: "viewReports", snake: "view_reports" },
        ] as const;
        const everyone = registeredStoreUsers(args.storeId, allRows);
        for (const f of fields) {
          if (args[f.arg] !== false) continue;
          for (const other of everyone) {
            if (other.username === args.username) continue;
            if (!other[f.snake]) continue;
            const values = {
              storeId: args.storeId,
              username: other.username,
              ...permissionColumns(other),
              updatedAt: new Date(),
            };
            values[f.arg] = false;
            const row = allRows.find(
              (r) =>
                r.storeId === args.storeId && r.username === other.username,
            );
            if (row) {
              await db
                .update(schema.userPermissions)
                .set(values)
                .where(
                  and(
                    eq(schema.userPermissions.storeId, args.storeId),
                    eq(schema.userPermissions.username, other.username),
                  ),
                );
            } else {
              await db.insert(schema.userPermissions).values(values);
            }
          }
        }
      }
      await persistMockQuiet(ctx);
      ctx.invalidateQueries();
      return { ok: true };
    },
  }),

  saveStoreManager: defineAction({
    description:
      "Saves ONE store's super user registration — the platform admin's only people-registration, and it exists ONLY while the store has no super user registered: he registers the store's super user of control (username + REQUIRED e-mail). Once a super user IS registered there is no registration anymore: this action then accepts ONLY an e-mail correction for that same super user and REJECTS any username change — the super user's name never changes here, and who the super user is never changes here. His password is not set here either: on the first registration a password is generated for him — in mock mode its hash becomes his credential and the plain text returns ONCE in senha_gerada for the temporary on-screen notice (nothing is sent anywhere); in real mode the endpoint generates and delivers it. Resetting it goes through the credential-request flow. Returns registered=true when this save completed the first registration (no e-mail was recorded before).",
    request: z.object({
      storeId: storeIdSchema,
      username: z
        .string()
        .trim()
        .min(3, "O usuário precisa de pelo menos 3 caracteres.")
        .max(30, "O usuário pode ter no máximo 30 caracteres."),
      email: z
        .string()
        .trim()
        .min(3, "O e-mail do super usuário é obrigatório.")
        .max(120)
        .email("Digite um e-mail válido para o super usuário."),
    }),
    response: z.object({
      ok: z.literal(true),
      username: z.string(),
      email: z.string(),
      registered: z.boolean(),
      senha_gerada: z.string().nullable(),
    }),
    async handler(
      ctx,
      args,
    ): Promise<{
      ok: true;
      username: string;
      email: string;
      registered: boolean;
      senha_gerada: string | null;
    }> {
      const username = args.username.toLowerCase();
      const email = args.email.toLowerCase();
      if (!/^[a-z0-9._-]+$/.test(username)) {
        throw new Error(
          "Use só letras, números, ponto, hífen ou underline no nome do usuário.",
        );
      }
      if (username === "admin") {
        throw new Error(
          "O super usuário de controle precisa ser um usuário da loja — escolha outro nome.",
        );
      }
      const db = ctx.db<typeof schema>();
      const store = await loadStore(ctx, args.storeId);
      if (!store) throw new Error("Loja não encontrada.");
      const rows = await db.select().from(schema.userPermissions);
      const registered = store.manager_email == null;
      const oldManager = store.manager_username;
      if (!registered && username !== oldManager) {
        // The store already HAS a super user registered: there is no
        // registration to redo and his name does not change — only his
        // e-mail may be corrected, with the username sent unchanged.
        throw new Error(
          "Esta conta já tem um super usuário cadastrado — o nome dele não pode ser trocado. Aqui só dá para alterar o e-mail dele, se for necessário.",
        );
      }
      if (username !== oldManager) {
        // A rename of the SAME person — never a swap of who the super
        // user is: the new name cannot belong to another user, here or
        // in any other store. One exception: the store's ORIGINAL
        // super-user name (a built-in with no row of its own) is this
        // same person's vacated slot when he was renamed away from it,
        // so renaming him back to it is still the same person.
        const mine = registeredStoreUsers(args.storeId, rows);
        const rowNames = new Set(
          rows
            .filter((r) => r.storeId === args.storeId)
            .map((r) => r.username),
        );
        const defaultManager = STORE_DEFAULTS.find(
          (d) => d.id === args.storeId,
        )?.manager_username;
        const takenByOther = mine.some(
          (u) =>
            u.username === username &&
            !(username === defaultManager && !rowNames.has(username)),
        );
        if (takenByOther) {
          throw new Error(
            `“${username}” já é outro usuário desta conta — trocar o nome do super usuário não transforma outra pessoa no super usuário. Escolha um nome novo para ele.`,
          );
        }
        if (await usernameTakenElsewhere(ctx, rows, args.storeId, username)) {
          throw new Error(
            `O usuário “${username}” já existe em outra conta da ferramenta — esse usuário não pode ser utilizado. Usuário é único, como um e-mail: escolha outro nome.`,
          );
        }
        await db
          .update(schema.userPermissions)
          .set({ username, updatedAt: new Date() })
          .where(
            and(
              eq(schema.userPermissions.storeId, args.storeId),
              eq(schema.userPermissions.username, oldManager),
            ),
          );
        await db
          .update(schema.credentialRequests)
          .set({ username })
          .where(
            and(
              eq(schema.credentialRequests.storeId, args.storeId),
              eq(schema.credentialRequests.username, oldManager),
            ),
          );
        // His credential (the login + password hash) follows the name.
        await db
          .update(schema.userCredentials)
          .set({ username, updatedAt: new Date() })
          .where(eq(schema.userCredentials.username, oldManager));
      }
      await saveStore(ctx, args.storeId, {
        managerUsername: username,
        managerEmail: email,
      });
      // Keep the super user's own row in sync: his e-mail lives there
      // too, and the row is created from his defaults when missing.
      const hadRow = rows.some(
        (r) => r.storeId === args.storeId && r.username === oldManager,
      );
      if (hadRow) {
        await db
          .update(schema.userPermissions)
          .set({ email, updatedAt: new Date() })
          .where(
            and(
              eq(schema.userPermissions.storeId, args.storeId),
              eq(schema.userPermissions.username, username),
            ),
          );
      } else {
        const d =
          PERMISSION_DEFAULTS[args.storeId]?.[oldManager] ??
          PERMISSION_DEFAULTS[args.storeId]?.[username] ??
          NEW_USER_DEFAULTS;
        await db.insert(schema.userPermissions).values({
          storeId: args.storeId,
          username,
          email,
          ...permissionColumns(d),
          updatedAt: new Date(),
        });
      }
      // FIRST registration of this store's super user: a password is
      // generated for him. Nothing is sent anywhere — in mock mode the
      // generated password's hash becomes his credential and the plain
      // text goes back ONCE in senha_gerada, for the temporary
      // on-screen notice; in real mode the endpoint generates and
      // delivers it (senha_gerada stays null). An e-mail correction of
      // an already-registered super user generates nothing.
      let senhaGerada: string | null = null;
      if (registered) {
        const config = await loadIntegration(ctx);
        if (config.mockEnabled) {
          senhaGerada = generateMockPassword();
          await setCredentialPassword(
            ctx,
            username,
            args.storeId,
            senhaGerada,
          );
        }
      }
      await persistMockQuiet(ctx);
      ctx.invalidateQueries();
      return { ok: true, username, email, registered, senha_gerada: senhaGerada };
    },
  }),

  replaceStoreManager: defineAction({
    description:
      "Replaces ONE store's super user of control (its manager) — a platform-admin operation from the Lojas screen. It is destructive by design: every user of the store loses ALL permissions (their rows are wiped and the built-in users are re-registered with nothing released) and must be registered/released again by the new super user, who starts with everything released. Other stores are untouched.",
    request: z.object({
      storeId: storeIdSchema,
      newManagerUsername: z
        .string()
        .trim()
        .min(3, "O usuário precisa de pelo menos 3 caracteres.")
        .max(30, "O usuário pode ter no máximo 30 caracteres."),
    }),
    response: z.object({
      ok: z.literal(true),
      wiped_users: z.number(),
      senha_gerada: z.string().nullable(),
    }),
    async handler(
      ctx,
      args,
    ): Promise<{ ok: true; wiped_users: number; senha_gerada: string | null }> {
      const username = args.newManagerUsername.toLowerCase();
      if (!/^[a-z0-9._-]+$/.test(username)) {
        throw new Error(
          "Use só letras, números, ponto, hífen ou underline no nome do usuário.",
        );
      }
      if (username === "admin") {
        throw new Error(
          "O super usuário de controle precisa ser um usuário da loja — escolha outro nome.",
        );
      }
      const db = ctx.db<typeof schema>();
      const store = await loadStore(ctx, args.storeId);
      if (!store) throw new Error("Loja não encontrada.");
      const rows = await db.select().from(schema.userPermissions);
      if (
        username !== store.manager_username &&
        (await usernameTakenElsewhere(ctx, rows, args.storeId, username))
      ) {
        throw new Error(
          `O usuário “${username}” já existe em outra conta da ferramenta — esse usuário não pode ser utilizado. Usuário é único, como um e-mail: escolha outro nome.`,
        );
      }
      const before = registeredStoreUsers(args.storeId, rows);
      // Wipe the store's people: every permission row of this store goes
      // away, then the built-in users come back with NOTHING released and
      // the new super user comes back with EVERYTHING released.
      await db
        .delete(schema.userPermissions)
        .where(eq(schema.userPermissions.storeId, args.storeId));
      const builtins = STORE_BUILTIN_USERS[args.storeId] ?? [];
      const now = new Date();
      for (const name of builtins) {
        if (name === username) continue;
        await db.insert(schema.userPermissions).values({
          storeId: args.storeId,
          username: name,
          ...permissionColumns(NO_PERMISSIONS),
          updatedAt: now,
        });
      }
      await db.insert(schema.userPermissions).values({
        storeId: args.storeId,
        username,
        ...permissionColumns(ALL_PERMISSIONS),
        updatedAt: now,
      });
      await saveStore(ctx, args.storeId, { managerUsername: username, managerDisabled: false });
      // The new super user gets a generated password: mock mode
      // stores its hash as his credential and returns the plain text
      // once (temporary on-screen notice); real mode leaves the
      // generation and delivery to the endpoint.
      const config = await loadIntegration(ctx);
      let senhaGerada: string | null = null;
      if (config.mockEnabled) {
        senhaGerada = generateMockPassword();
        await setCredentialPassword(ctx, username, args.storeId, senhaGerada);
      }
      await persistMockQuiet(ctx);
      ctx.invalidateQueries();
      return { ok: true, wiped_users: before.length, senha_gerada: senhaGerada };
    },
  }),

  setStoreActive: defineAction({
    description:
      "Activates or inactivates ONE whole store/account — a platform-admin administrative operation (e.g. inactivating for non-payment). While inactive, nobody can enter that store: its people keep their accounts, but the store's panel is blocked until the admin reactivates it. An optional reason note is kept with the inactivation.",
    request: z.object({
      storeId: storeIdSchema,
      active: z.boolean(),
      reason: z.string().trim().max(120).optional(),
    }),
    response: z.object({ ok: z.literal(true) }),
    async handler(ctx, args): Promise<{ ok: true }> {
      const store = await loadStore(ctx, args.storeId);
      if (!store) throw new Error("Loja não encontrada.");
      await saveStore(ctx, args.storeId, {
        active: args.active,
        inactiveReason: args.active ? null : (args.reason ?? null),
      });
      await persistMockQuiet(ctx);
      ctx.invalidateQueries();
      return { ok: true };
    },
  }),

  setStoreManagerDisabled: defineAction({
    description:
      "RETIRED: the platform admin can NOT disable a store's super user of control — that operation no longer exists (what he can switch off is the whole store's access, via setStoreActive). Kept only so old clients fail with a clear message instead of a missing action.",
    request: z.object({
      storeId: storeIdSchema,
      disabled: z.boolean(),
    }),
    response: z.object({ ok: z.literal(true) }),
    async handler(): Promise<{ ok: true }> {
      throw new Error(
        "O super usuário não pode ser desativado. Para bloquear o acesso, inative a conta (a loja) — o super usuário continua existindo nela.",
      );
    },
  }),

  createCredentialRequest: defineAction({
    description:
      "Opens a credential-change request for ONE store's super user — a platform-admin operation. kind 'senha': a request to generate a NEW password (nothing is changed yet; on the super user's approval a new password is generated, his credential hash is replaced, and in mock mode the generated password is shown to him once, on his own screen — nothing is sent anywhere; in real mode the endpoint generates and delivers it). kind 'login': an exceptional request to rename the super user's login, applied everywhere only if he approves. The request waits for the super user's approval (status aguardando_aprovacao).",
    request: z.object({
      storeId: storeIdSchema,
      kind: z.enum(["senha", "login"]),
      newUsername: z.string().trim().max(30).optional(),
    }),
    response: z.object({ ok: z.literal(true), id: z.number() }),
    async handler(ctx, args): Promise<{ ok: true; id: number }> {
      const db = ctx.db<typeof schema>();
      const store = await loadStore(ctx, args.storeId);
      if (!store) throw new Error("Loja não encontrada.");
      const target = store.manager_username;
      if (target === "admin") {
        throw new Error(
          "O super usuário desta conta é o próprio admin da ferramenta — a credencial dele não muda por aqui.",
        );
      }
      let newUsername: string | null = null;
      if (args.kind === "login") {
        newUsername = (args.newUsername ?? "").toLowerCase();
        if (!/^[a-z0-9._-]{3,30}$/.test(newUsername)) {
          throw new Error(
            "Informe o novo login: 3 a 30 caracteres, só letras, números, ponto, hífen ou underline.",
          );
        }
        if (newUsername === target) {
          throw new Error("O novo login é igual ao atual.");
        }
        const allRows = await db.select().from(schema.userPermissions);
        for (const def of STORE_DEFAULTS) {
          if (
            registeredStoreUsers(def.id, allRows).some(
              (u) => u.username === newUsername,
            )
          ) {
            throw new Error(
              `O login “${newUsername}” já está em uso na conta ${def.name}.`,
            );
          }
        }
      }
      const pending = await db
        .select()
        .from(schema.credentialRequests)
        .where(
          and(
            eq(schema.credentialRequests.storeId, args.storeId),
            eq(schema.credentialRequests.username, target),
            eq(schema.credentialRequests.kind, args.kind),
            eq(schema.credentialRequests.status, "aguardando_aprovacao"),
          ),
        );
      if (pending.length > 0) {
        throw new Error(
          "Já existe uma solicitação desse tipo aguardando a aprovação do super usuário.",
        );
      }
      const inserted = await db
        .insert(schema.credentialRequests)
        .values({
          storeId: args.storeId,
          username: target,
          kind: args.kind,
          newUsername,
          status: "aguardando_aprovacao",
          createdAt: new Date(),
        })
        .returning({ id: schema.credentialRequests.id });
      const row = inserted[0];
      if (!row) throw new Error("Não foi possível abrir a solicitação.");
      await persistMockQuiet(ctx);
      ctx.invalidateQueries();
      return { ok: true, id: row.id };
    },
  }),

  listCredentialRequests: defineAction({
    description:
      "Lists the credential-change requests (new password generation and login rename) with their status: aguardando_aprovacao, concluida or recusada. The admin sees the requests he opened; a store's super user sees the ones waiting for HIS approval.",
    request: z.object({}),
    response: z.object({
      requests: z.array(
        z.object({
          id: z.number(),
          store_id: z.string(),
          username: z.string(),
          kind: z.enum(["senha", "login"]),
          new_username: z.string().nullable(),
          status: z.enum(["aguardando_aprovacao", "concluida", "recusada"]),
          created_at: z.string(),
        }),
      ),
    }),
    async handler(ctx) {
      const db = ctx.db<typeof schema>();
      const rows = await db
        .select()
        .from(schema.credentialRequests)
        .orderBy(desc(schema.credentialRequests.id));
      return {
        requests: rows.map((r) => ({
          id: r.id,
          store_id: r.storeId,
          username: r.username,
          kind: r.kind,
          new_username: r.newUsername,
          status: r.status,
          created_at: r.createdAt.toISOString(),
        })),
      };
    },
  }),

  resolveCredentialRequest: defineAction({
    description:
      "The super user approves or refuses a credential request opened for him. Approving 'senha' generates a NEW password for him: in mock mode a tiny 3-character password is generated, its HASH replaces his credential (and lands in the mock JSON), the old password stops working, and the plain text returns ONCE in nova_senha so his screen can show it temporarily — nothing is sent by e-mail or anywhere else; in real mode nova_senha is null and the backend endpoint generates and delivers the password. Approving 'login' renames his username everywhere (permission rows, the store's manager field and his credential); the new name must be free across the whole tool, since usernames are unique like e-mails. Refusing just closes the request.",
    request: z.object({
      id: z.number().int().positive(),
      approve: z.boolean(),
    }),
    response: z.object({
      ok: z.literal(true),
      nova_senha: z.string().nullable(),
    }),
    async handler(
      ctx,
      args,
    ): Promise<{ ok: true; nova_senha: string | null }> {
      const db = ctx.db<typeof schema>();
      const rows = await db
        .select()
        .from(schema.credentialRequests)
        .where(eq(schema.credentialRequests.id, args.id))
        .limit(1);
      const req = rows[0];
      if (!req) throw new Error("Solicitação não encontrada.");
      if (req.status !== "aguardando_aprovacao") {
        throw new Error("Esta solicitação já foi decidida.");
      }
      if (!args.approve) {
        await db
          .update(schema.credentialRequests)
          .set({ status: "recusada", resolvedAt: new Date() })
          .where(eq(schema.credentialRequests.id, args.id));
        await persistMockQuiet(ctx);
        ctx.invalidateQueries();
        return { ok: true, nova_senha: null };
      }
      if (req.kind === "login" && req.newUsername) {
        // Usernames are unique across the tool: the new login cannot be
        // a name anybody else already uses, in this or any other store
        // (any row or built-in with that name belongs to someone else —
        // his own rows still carry his current name).
        const permRows = await db.select().from(schema.userPermissions);
        const allStores = await loadStores(ctx);
        const nameTaken =
          permRows.some((r) => r.username === req.newUsername) ||
          Object.values(STORE_BUILTIN_USERS).some((names) =>
            names.includes(req.newUsername as string),
          ) ||
          allStores.some((s) => s.manager_username === req.newUsername);
        if (nameTaken) {
          throw new Error(
            `O usuário “${req.newUsername}” já existe na ferramenta. Usuário é único, como um e-mail — a troca de login não pode usar esse nome.`,
          );
        }
        // Rename everywhere he appears: his permission rows, his
        // credential and the store where he is the super user.
        await db
          .update(schema.userPermissions)
          .set({ username: req.newUsername, updatedAt: new Date() })
          .where(eq(schema.userPermissions.username, req.username));
        await db
          .update(schema.userCredentials)
          .set({ username: req.newUsername, updatedAt: new Date() })
          .where(eq(schema.userCredentials.username, req.username));
        const stores = await loadStores(ctx);
        for (const s of stores) {
          if (s.manager_username === req.username) {
            await saveStore(ctx, s.id, { managerUsername: req.newUsername });
          }
        }
      }
      // kind "senha": approving generates the NEW password. Mock
      // mode: a 3-character password is generated here, its hash
      // REPLACES his credential hash (the old password dies, and the
      // new hash lands in the mock JSON), and the plain text returns
      // once in nova_senha for the temporary on-screen notice —
      // nothing is sent anywhere. Real mode: the endpoint generates
      // and delivers it; nova_senha stays null.
      let novaSenha: string | null = null;
      if (req.kind === "senha") {
        const config = await loadIntegration(ctx);
        if (config.mockEnabled) {
          novaSenha = generateMockPassword();
          await setCredentialPassword(
            ctx,
            req.username,
            req.storeId,
            novaSenha,
          );
        }
      }
      await db
        .update(schema.credentialRequests)
        .set({ status: "concluida", resolvedAt: new Date() })
        .where(eq(schema.credentialRequests.id, args.id));
      await persistMockQuiet(ctx);
      ctx.invalidateQueries();
      return { ok: true, nova_senha: novaSenha };
    },
  }),

  lookupByCode: defineAction({
    description:
      "Simulates the simple product consultation used by the SKU and barcode cadastro modes: looks the typed code up in a small demonstration catalog and returns the product data (title, vehicle, years, side, condition, part number, OEM, reference price, stock) when found — no photo analysis involved.",
    request: z.object({
      mode: z.enum(["sku", "codigo_barras"]),
      code: z.string().trim().min(1).max(40),
    }),
    response: z.object({
      found: z.boolean(),
      product: z
        .object({
          title: z.string(),
          vehicle: z.string(),
          years: z.string(),
          side: z.string(),
          condition: z.string(),
          part_number: z.string(),
          oem: z.string(),
          price: z.number(),
          stock: z.number(),
          sku: z.string(),
          barcode: z.string(),
          photo_key: z.string().nullable(),
        })
        .nullable(),
    }),
    async handler(ctx, args) {
      const wanted =
        args.mode === "sku"
          ? args.code.toUpperCase()
          : args.code.replace(/\D/g, "");
      // The consultation base lives in the mock JSON (catalogos.
      // consulta_codigos) — the code keeps only the bootstrap copy.
      const catalogs = await loadCatalogs(ctx);
      const hit = catalogs.codeCatalog.find((entry) =>
        args.mode === "sku"
          ? entry.sku.toUpperCase() === wanted
          : entry.barcode.replace(/\D/g, "") === wanted,
      );
      if (!hit) return { found: false, product: null };
      return {
        found: true,
        product: {
          title: hit.title,
          vehicle: hit.vehicle,
          years: hit.years,
          side: hit.side,
          condition: hit.condition,
          part_number: hit.partNumber,
          oem: hit.oem,
          price: hit.price,
          stock: hit.stock,
          sku: hit.sku,
          barcode: hit.barcode,
          photo_key: hit.photoKey,
        },
      };
    },
  }),

  seedPriceCatalog: defineAction({
    description:
      "Tops the ads catalog up to 40 items with simulated example ads (active and inactive) and assigns each published/paused ad a market median reference, leaving exactly 10 of them priced outside the fair band (some too high, some too low) for the price analysis page. Runs only where data is missing; never overwrites existing prices or references.",
    request: z.object({ storeId: storeIdSchema }),
    response: z.object({
      added: z.number(),
      assigned: z.number(),
      total: z.number(),
    }),
    async handler(ctx, args) {
      const db = ctx.db<typeof schema>();
      const existing = await db
        .select()
        .from(schema.ads)
        .where(eq(schema.ads.storeId, args.storeId));
      let added = 0;
      const missing = PRICE_CATALOG_TARGET - existing.length;
      if (missing > 0) {
        const now = Date.now();
        // The top-up items come from the mock JSON's catalogs, like
        // every other seed — the code keeps only the bootstrap copy.
        const catalogs = await loadCatalogs(ctx);
        const batch = (args.storeId === "istranhu"
          ? (catalogs.byStore["istranhu"] ?? []).filter(
              (a) => a.stage === "publicado" || a.stage === "pausado",
            )
          : catalogs.priceExtra
        ).slice(0, missing);
        if (batch.length > 0) {
          await db.insert(schema.ads).values(
            batch.map((ad, index) => ({
              storeId: args.storeId,
              title: ad.title,
              photoKey: ad.photoKey,
              price: ad.price,
              stock: ad.stock,
              sku: ad.sku,
              mlId: ad.mlId,
              stage: ad.stage,
              notes: ad.notes,
              createdAt: new Date(now - (index + 20) * 3_600_000),
              updatedAt: new Date(now - (index + 20) * 3_600_000),
            })),
          );
          added = batch.length;
        }
      }
      // Assign market medians to analysis candidates that don't have one
      // yet. Exactly 10 end up outside the ±12% band: every 3rd candidate
      // starting at index 1, alternating too-high / too-low.
      const rows = await db
        .select()
        .from(schema.ads)
        .where(eq(schema.ads.storeId, args.storeId))
        .orderBy(schema.ads.id);
      const candidates = rows.filter(
        (r) =>
          r.price != null &&
          (r.stage === "publicado" || r.stage === "pausado"),
      );
      const alreadyWrong = candidates.filter(
        (r) => r.marketPrice != null && priceStatus(r.price!, r.marketPrice) !== "ok",
      ).length;
      let wrongBudget = Math.max(0, 10 - alreadyWrong);
      let assigned = 0;
      let wrongSeen = 0;
      for (let i = 0; i < candidates.length; i++) {
        const row = candidates[i]!;
        if (row.marketPrice != null) continue;
        const price = row.price!;
        let market: number;
        const makeWrong = wrongBudget > 0 && i % 3 === 1;
        if (makeWrong) {
          wrongBudget -= 1;
          // Alternate: even wrong picks are priced too high (market well
          // below the price), odd picks too low (market well above).
          market =
            wrongSeen % 2 === 0
              ? price * (0.6 + (wrongSeen % 3) * 0.05)
              : price * (1.32 + (wrongSeen % 3) * 0.09);
          wrongSeen += 1;
        } else {
          market = price * (0.96 + ((row.id * 7) % 9) / 100);
        }
        await db
          .update(schema.ads)
          .set({ marketPrice: Math.round(market * 10) / 10 })
          .where(eq(schema.ads.id, row.id));
        assigned += 1;
      }
      await persistMockQuiet(ctx);
      ctx.invalidateQueries();
      const totalRows = await db
        .select({ id: schema.ads.id })
        .from(schema.ads)
        .where(eq(schema.ads.storeId, args.storeId));
      return { added, assigned, total: totalRows.length };
    },
  }),

  seedUniaoCatalog300: defineAction({
    description:
      "Tops União Auto Peças' example catalog up to 300 registered ads so the pagination can be exercised: inserts only the missing count as deterministic example ads (parts × vehicles, SKUs with the CAT- prefix, most of them published), never touching existing rows. Idempotent — a second run adds nothing.",
    request: z.object({}),
    response: z.object({ added: z.number(), total: z.number() }),
    async handler(ctx) {
      const db = ctx.db<typeof schema>();
      const existing = await db
        .select({ id: schema.ads.id, sku: schema.ads.sku })
        .from(schema.ads)
        .where(eq(schema.ads.storeId, "uniao"));
      const missing = UNIAO_CATALOG_TARGET - existing.length;
      if (missing <= 0) return { added: 0, total: existing.length };
      const usedSkus = new Set(
        existing.map((r) => r.sku).filter((s): s is string => !!s),
      );
      const now = Date.now();
      const rows: Array<typeof schema.ads.$inferInsert> = [];
      let skuSeq = 0;
      for (let i = 0; i < missing; i++) {
        const part = BULK_PARTS[i % BULK_PARTS.length]!;
        const vehicle =
          BULK_VEHICLES[
            (i * 5 + Math.floor(i / BULK_PARTS.length)) %
              BULK_VEHICLES.length
          ]!;
        let sku = "";
        do {
          skuSeq += 1;
          sku = `CAT-${String(skuSeq).padStart(4, "0")}`;
        } while (usedSkus.has(sku));
        usedSkus.add(sku);
        const stage =
          BULK_STAGE_PATTERN[i % BULK_STAGE_PATTERN.length] ?? "publicado";
        const published = PUBLISHED_STAGES.includes(stage);
        // Deterministic price wobble around the part's base price.
        const wobble = ((i * 37) % 160) - 70;
        const price = Math.max(29.9, Math.floor(part.base + wobble) + 0.9);
        rows.push({
          storeId: "uniao",
          title: `${part.name} ${vehicle}`,
          photoKey: part.photoKey,
          price,
          stock: ((i * 7) % 20) + 1,
          sku,
          mlId: published ? `MLB${4020000000 + i * 137}` : null,
          stage,
          notes: "Anúncio de exemplo do catálogo ampliado (paginação).",
          createdAt: new Date(now - (i + 40) * 3_600_000),
          updatedAt: new Date(now - (i + 40) * 3_600_000),
        });
      }
      await db.insert(schema.ads).values(rows);
      await persistMockQuiet(ctx);
      ctx.invalidateQueries();
      return { added: rows.length, total: existing.length + rows.length };
    },
  }),

  getPriceAnalysis: defineAction({
    description:
      "Simulates the backend price check against Mercado Livre: returns every active (publicado) and inactive (pausado) ad with its price, the market median and fair band found for it, the deviation status (ok / acima / abaixo), the last ML sync result, and summary counts.",
    request: z.object({ storeId: storeIdSchema }),
    response: z.object({
      items: z.array(
        z.object({
          id: z.number(),
          title: z.string(),
          photo_key: z.string().nullable(),
          ml_id: z.string().nullable(),
          active: z.boolean(),
          price: z.number(),
          market_price: z.number(),
          band_min: z.number(),
          band_max: z.number(),
          comparables: z.number(),
          deviation_pct: z.number(),
          status: z.enum(["ok", "acima", "abaixo"]),
          ml_sync_status: z.enum(["sincronizado", "falhou"]).nullable(),
          ml_sync_message: z.string().nullable(),
        }),
      ),
      summary: z.object({
        total: z.number(),
        wrong: z.number(),
        above: z.number(),
        below: z.number(),
        ok: z.number(),
        catalog_total: z.number(),
      }),
    }),
    async handler(ctx, args) {
      const db = ctx.db<typeof schema>();
      const rows = await db
        .select()
        .from(schema.ads)
        .where(eq(schema.ads.storeId, args.storeId))
        .orderBy(schema.ads.id);
      const items = rows
        .filter(
          (r) =>
            r.price != null &&
            r.marketPrice != null &&
            (r.stage === "publicado" || r.stage === "pausado"),
        )
        .map((r) => {
          const price = r.price!;
          const market = r.marketPrice!;
          const status = priceStatus(price, market);
          return {
            id: r.id,
            title: r.title,
            photo_key: r.photoKey,
            ml_id: r.mlId,
            active: r.stage === "publicado",
            price,
            market_price: market,
            band_min: Math.round(market * 0.88 * 10) / 10,
            band_max: Math.round(market * 1.12 * 10) / 10,
            comparables: 5 + (r.id % 9),
            deviation_pct: Math.round(((price - market) / market) * 100),
            status,
            ml_sync_status: r.mlSyncStatus,
            ml_sync_message: r.mlSyncMessage,
          };
        });
      const wrongItems = items.filter((i) => i.status !== "ok");
      return {
        items,
        summary: {
          total: items.length,
          wrong: wrongItems.length,
          above: wrongItems.filter((i) => i.status === "acima").length,
          below: wrongItems.filter((i) => i.status === "abaixo").length,
          ok: items.length - wrongItems.length,
          catalog_total: rows.length,
        },
      };
    },
  }),

  applyPriceCorrections: defineAction({
    description:
      "Applies price corrections (up to 50 at once): saves each new price in the panel and simulates sending it to the Mercado Livre publication, returning per-ad whether the publication was updated or not (a first send can fail in the simulation; resending the same ad succeeds).",
    request: z.object({
      corrections: z
        .array(
          z.object({
            id: z.number().int().positive(),
            price: z.number().min(0).max(999999),
          }),
        )
        .min(1)
        .max(50),
    }),
    response: z.object({
      results: z.array(
        z.object({
          id: z.number(),
          ml_updated: z.boolean(),
          message: z.string(),
        }),
      ),
    }),
    async handler(ctx, args) {
      const db = ctx.db<typeof schema>();
      const results: Array<{ id: number; ml_updated: boolean; message: string }> = [];
      for (const correction of args.corrections) {
        const rows = await db
          .select()
          .from(schema.ads)
          .where(eq(schema.ads.id, correction.id))
          .limit(1);
        const row = rows[0];
        if (!row) continue;
        // Simulated ML publication sync: a first send fails for a
        // deterministic slice of ads; resending a failed one goes through.
        const failsFirstSend = correction.id % 5 === 2;
        const mlUpdated = !(failsFirstSend && row.mlSyncStatus !== "falhou");
        const message = mlUpdated
          ? "Preço atualizado na publicação do Mercado Livre."
          : "Não foi alterado na publicação do Mercado Livre: a atualização foi recusada desta vez. O preço novo vale só no painel — reenvie para publicar.";
        await db
          .update(schema.ads)
          .set({
            price: correction.price,
            mlSyncStatus: mlUpdated ? "sincronizado" : "falhou",
            mlSyncMessage: message,
            updatedAt: new Date(),
          })
          .where(eq(schema.ads.id, correction.id));
        results.push({ id: correction.id, ml_updated: mlUpdated, message });
      }
      await persistMockQuiet(ctx);
      ctx.invalidateQueries();
      return { results };
    },
  }),

  republishAdsWithNewIdentity: defineAction({
    description:
      "Republishes, in bulk, ONE store's published ads whose visual identity is outdated (template_outdated): the ads the user selected in the republication queue are re-stamped with the CURRENT identity state (template version + HTML switch state), so the outdated warning disappears, and the republication is RECORDED on each ad (template_republished_at). The Mercado Livre republication itself is simulated in the MVP mock, like the price sync: the description would go out again with the current identity HTML (or plain text, when the identity is off). Ads that are not outdated — or do not belong to the store — are skipped and reported per ad. This function belongs to whoever holds the 'Mudar a identidade visual' release (edit_identity) — the same release that changes the identity; enforcement is front-end mock, like the other releases.",
    request: z.object({
      storeId: storeIdSchema,
      ids: z.array(z.number().int().positive()).min(1).max(500),
    }),
    response: z.object({
      results: z.array(
        z.object({
          id: z.number(),
          republished: z.boolean(),
          message: z.string(),
        }),
      ),
      republished_count: z.number(),
      // The identity version now in force — the one the republished
      // ads were stamped with.
      template_version: z.number(),
    }),
    async handler(ctx, args) {
      const db = ctx.db<typeof schema>();
      const current = await currentTemplateState(ctx);
      const now = new Date();
      const results: Array<{
        id: number;
        republished: boolean;
        message: string;
      }> = [];
      let republishedCount = 0;
      for (const id of args.ids) {
        const rows = await db
          .select()
          .from(schema.ads)
          .where(
            and(eq(schema.ads.id, id), eq(schema.ads.storeId, args.storeId)),
          )
          .limit(1);
        const row = rows[0];
        if (!row) {
          results.push({
            id,
            republished: false,
            message: "Anúncio não encontrado nesta conta.",
          });
          continue;
        }
        if (!templateOutdated(row, current)) {
          results.push({
            id,
            republished: false,
            message:
              "Este anúncio já está com a identidade atual — nada para republicar.",
          });
          continue;
        }
        await db
          .update(schema.ads)
          .set({
            templateVersion: current.version,
            templateEnabled: current.enabled,
            templateRepublishedAt: now,
            updatedAt: now,
          })
          .where(eq(schema.ads.id, id));
        republishedCount += 1;
        results.push({
          id,
          republished: true,
          message: `Republicado com a nova identidade (versão ${current.version}) — a descrição foi atualizada na publicação do Mercado Livre (simulação do MVP).`,
        });
      }
      await persistMockQuiet(ctx);
      ctx.invalidateQueries();
      return {
        results,
        republished_count: republishedCount,
        template_version: current.version,
      };
    },
  }),

} satisfies ActionsModule;
