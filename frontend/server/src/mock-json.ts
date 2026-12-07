// The JSON-text mock: the mock is a FICTITIOUS ENDPOINT (a fake
// backend), and behind that endpoint everything is saved in ONE JSON
// text — "aquele mock que usa JSON para salvar tudo em modo texto".
//
// The global environment config only swaps the BASE URL: while
// isMockEnabled is on, every call goes to `mockEndpoint` (this file's
// DEFAULT_MOCK_ENDPOINT, a localhost address, until the admin changes
// it); when it is off, the same calls go to the real `apiEndpoint`.
// Nothing else in the system changes — which is the whole point of
// keeping the mock behind the same dialogue as the real backend.
//
// This module owns the document:
//   buildMockDocument   — assembles the whole state (configurações,
//                         lojas, usuários/liberações, solicitações de
//                         credencial, anúncios) as one JSON-ready
//                         object, images embedded as base64 text;
//   persistMockDocument — saves that document, as text, in the
//                         data/mock.json FILE on disk (there is no
//                         database anymore — the JSON is the storage);
//   applyMockDocument   — the reverse: an imported JSON text REPLACES
//                         the whole state, decoding the base64 images
//                         back into blob storage.
//
// IMAGES AS TEXT: every image the server saves is base64 inside the
// JSON — no binary ever lives outside it. The stores' custom banner
// logos (uploadBannerLogo) live under
// `imagens.logos_personalizados[lojaId] = { mime, base64 }`; the
// example ads' photos and the stores' default logos live under
// `imagens.fotos_exemplo[photo_key]` and `imagens.logos_padrao[lojaId]`
// in the same { mime, base64 } shape. That is the mock's photo
// "database": the real API keeps the very same base64 in the
// PostgreSQL table `arquivos` (keys fotos/<key>, logos-padrao/<key>)
// and serves it at GET /arquivos/<key>; on import, this mock decodes
// them into blob storage under the same keys.

import type { Ctx } from "./space-sdk";
import { eq } from "./json-db";
import * as schema from "./schema";
import { registeredStoreUsers } from "./permissions";

// The mock endpoint's built-in base URL — the fictitious backend the
// exported system runs on the developer's own machine. The admin can
// point it anywhere on the Integração screen (updateIntegration).
export const DEFAULT_MOCK_ENDPOINT = "http://localhost:5057";

export type MockLogoImage = { mime: string; base64: string };

// The seed/reference catalogs that used to be hardcoded arrays in the
// server source: the example ads per store, the extra price-analysis
// items and the SKU/barcode consultation base. They live IN the
// document now — the seed actions read them from here (the code keeps
// only the bootstrap copy used to write the very first document).
export type MockCatalogs = {
  anuncios_exemplo: Record<string, Array<Record<string, unknown>>>;
  precos_extra: Array<Record<string, unknown>>;
  consulta_codigos: Array<Record<string, unknown>>;
};

export type MockDocument = {
  versao: number;
  atualizado_em: string;
  configuracoes: Record<string, unknown>;
  lojas: Array<Record<string, unknown>>;
  usuarios: Array<Record<string, unknown>>;
  // One credential per person who can log in: username, store (null
  // for the platform admin), role and the password HASH — the login
  // validates against this hash; the password itself is never stored.
  credenciais: Array<Record<string, unknown>>;
  solicitacoes_credencial: Array<Record<string, unknown>>;
  anuncios: Array<Record<string, unknown>>;
  catalogos: MockCatalogs | null;
  // The built-in defaults that bootstrap the tool (store defaults,
  // built-in users and e-mails, permission defaults, limits, the
  // default identity HTML): carried in the document so nothing the
  // system runs on exists only in code.
  padroes: Record<string, unknown> | null;
  imagens: {
    logos_personalizados: Record<string, MockLogoImage>;
    fotos_exemplo: Record<string, MockLogoImage>;
    logos_padrao: Record<string, MockLogoImage>;
  };
};

// Extra sections a caller can hand to the document builder (the code
// bootstrap copy, on the first writes); when omitted, the sections
// are carried over from the document already on file.
export type MockExtras = {
  catalogos?: MockCatalogs | null;
  padroes?: Record<string, unknown> | null;
  fotosExemplo?: Record<string, MockLogoImage>;
  logosPadrao?: Record<string, MockLogoImage>;
};

export type MockCounts = {
  lojas: number;
  usuarios: number;
  credenciais: number;
  anuncios: number;
  solicitacoes: number;
  catalogos: number;
  imagens_base64: number;
};

export function mockCounts(doc: MockDocument): MockCounts {
  const catalogos = doc.catalogos
    ? Object.values(doc.catalogos.anuncios_exemplo).reduce(
        (sum, list) => sum + list.length,
        0,
      ) +
      doc.catalogos.precos_extra.length +
      doc.catalogos.consulta_codigos.length
    : 0;
  return {
    lojas: doc.lojas.length,
    usuarios: doc.usuarios.length,
    credenciais: doc.credenciais.length,
    anuncios: doc.anuncios.length,
    solicitacoes: doc.solicitacoes_credencial.length,
    catalogos,
    imagens_base64:
      Object.keys(doc.imagens.logos_personalizados).length +
      Object.keys(doc.imagens.fotos_exemplo).length +
      Object.keys(doc.imagens.logos_padrao).length,
  };
}

function iso(value: Date | null | undefined): string | null {
  return value ? value.toISOString() : null;
}

// The sections of the SAVED document that live ONLY inside the JSON
// text (they have no working table): the base64 logos, the seed
// catalogs and the built-in defaults. Rebuilding the document from
// the working tables must never lose them, so they are carried over
// from the document already on file.
type StoredSections = {
  logos: Record<string, MockLogoImage>;
  fotosExemplo: Record<string, MockLogoImage>;
  logosPadrao: Record<string, MockLogoImage>;
  catalogos: MockCatalogs | null;
  padroes: Record<string, unknown> | null;
};

async function storedSections(ctx: Ctx): Promise<StoredSections> {
  // Sem banco: as seções só-do-JSON moram no próprio JsonDatabase
  // (ctx.db().extras), carregadas do arquivo na subida do servidor e
  // regravadas com ele a cada escrita.
  const extras = ctx.db().extras;
  return {
    logos: { ...extras.logos },
    fotosExemplo: { ...extras.fotosExemplo },
    logosPadrao: { ...extras.logosPadrao },
    catalogos: parseCatalogs(extras.catalogos),
    padroes:
      extras.padroes &&
      typeof extras.padroes === "object" &&
      !Array.isArray(extras.padroes)
        ? extras.padroes
        : null,
  };
}

// Reads ONLY the document-only sections (catalogs and defaults) from
// the saved document — the seed actions consult the catalogs from
// here, so editing them in the JSON changes what gets seeded.
export async function readStoredCatalogs(
  ctx: Ctx,
): Promise<MockCatalogs | null> {
  return (await storedSections(ctx)).catalogos;
}

export async function readStoredExtras(ctx: Ctx): Promise<MockExtras> {
  const s = await storedSections(ctx);
  return { catalogos: s.catalogos, padroes: s.padroes };
}

function parseCatalogs(value: unknown): MockCatalogs | null {
  if (!value || typeof value !== "object" || Array.isArray(value)) {
    return null;
  }
  const rec = value as Record<string, unknown>;
  const exemplo: Record<string, Array<Record<string, unknown>>> = {};
  const exemploRec = rec["anuncios_exemplo"];
  if (exemploRec && typeof exemploRec === "object" && !Array.isArray(exemploRec)) {
    for (const [key, list] of Object.entries(
      exemploRec as Record<string, unknown>,
    )) {
      exemplo[key] = asArray(list);
    }
  }
  return {
    anuncios_exemplo: exemplo,
    precos_extra: asArray(rec["precos_extra"]),
    consulta_codigos: asArray(rec["consulta_codigos"]),
  };
}

// Assembles the ENTIRE mock state as one JSON-ready document. The
// document-only sections (base64 logos, catalogs, defaults) are
// carried over from the saved document, unless an override is passed
// in (a fresh logo upload, or the code bootstrap on the first write).
export async function buildMockDocument(
  ctx: Ctx,
  logoImages?: Record<string, MockLogoImage>,
  extras?: MockExtras,
): Promise<MockDocument> {
  const db = ctx.db<typeof schema>();
  const [settingsRows, storeRows, userRows, credentialRows, requestRows, adRows] =
    await Promise.all([
      db.select().from(schema.appSettings),
      db.select().from(schema.stores),
      db.select().from(schema.userPermissions),
      db.select().from(schema.userCredentials),
      db.select().from(schema.credentialRequests),
      db.select().from(schema.ads),
    ]);
  const stored = await storedSections(ctx);
  const s = settingsRows[0];
  const configuracoes: Record<string, unknown> = s
    ? {
        cadastro_start_field: s.cadastroStartField,
        appearance: s.appearance,
        ad_template_enabled: s.adTemplateEnabled,
        ad_template_html: s.adTemplateHtml,
        ad_template_version: s.adTemplateVersion,
        sales_fee_percent: s.salesFeePercent,
        page_size: s.pageSize,
        price_page_size: s.pricePageSize,
        report_page_size: s.reportPageSize,
        republish_page_size: s.republishPageSize,
        mock_enabled: s.mockEnabled,
        api_endpoint: s.apiEndpoint,
        mock_endpoint: s.mockEndpoint,
      }
    : {};
  return {
    versao: 1,
    atualizado_em: new Date().toISOString(),
    configuracoes,
    lojas: storeRows.map((r) => ({
      id: r.id,
      name: r.name,
      tagline: r.tagline,
      theme: r.theme,
      logo: r.logo,
      custom_logo_key: r.customLogoKey,
      manager_username: r.managerUsername,
      manager_email: r.managerEmail,
      manager_disabled: r.managerDisabled,
      active: r.active,
      inactive_reason: r.inactiveReason,
      photo_limit_per_ad: r.photoLimitPerAd,
      photo_limit_max: r.photoLimitMax,
      ai_confidence_threshold: r.aiConfidenceThreshold,
      updated_at: iso(r.updatedAt),
    })),
    // EVERY user of every store, with the flags (liberações) in
    // force — built-in users included, merged over their saved rows,
    // so the flags live in the JSON even before anyone saves them.
    usuarios: storeRows.flatMap((store) =>
      registeredStoreUsers(store.id, userRows).map((u) => ({
        store_id: store.id,
        username: u.username,
        email: u.email,
        create_ads: u.create_ads,
        publish_ads: u.publish_ads,
        change_price: u.change_price,
        edit_identity: u.edit_identity,
        edit_banner: u.edit_banner,
        edit_margin: u.edit_margin,
        edit_photo_limit: u.edit_photo_limit,
        edit_ai_threshold: u.edit_ai_threshold,
        validate_price: u.validate_price,
        view_reports: u.view_reports,
        updated_at: iso(
          userRows.find(
            (r) => r.storeId === store.id && r.username === u.username,
          )?.updatedAt,
        ),
      })),
    ),
    // The credentials: who can log in, and the HASH each login is
    // validated against. Generating a new password rewrites the hash
    // here — the password itself never appears anywhere.
    credenciais: credentialRows.map((r) => ({
      username: r.username,
      store_id: r.storeId,
      papel: r.role,
      senha_hash: r.passwordHash,
      updated_at: iso(r.updatedAt),
    })),
    solicitacoes_credencial: requestRows.map((r) => ({
      id: r.id,
      store_id: r.storeId,
      username: r.username,
      kind: r.kind,
      new_username: r.newUsername,
      status: r.status,
      created_at: iso(r.createdAt),
      resolved_at: iso(r.resolvedAt),
    })),
    anuncios: adRows.map((r) => ({
      id: r.id,
      store_id: r.storeId,
      title: r.title,
      photo_key: r.photoKey,
      price: r.price,
      stock: r.stock,
      sku: r.sku,
      barcode: r.barcode,
      part_number: r.partNumber,
      oem_code: r.oemCode,
      ml_id: r.mlId,
      stage: r.stage,
      notes: r.notes,
      template_version: r.templateVersion,
      template_enabled: r.templateEnabled,
      template_republished_at: iso(r.templateRepublishedAt),
      market_price: r.marketPrice,
      ml_sync_status: r.mlSyncStatus,
      ml_sync_message: r.mlSyncMessage,
      created_at: iso(r.createdAt),
      updated_at: iso(r.updatedAt),
    })),
    catalogos: extras?.catalogos ?? stored.catalogos,
    padroes: extras?.padroes ?? stored.padroes,
    imagens: {
      logos_personalizados: logoImages ?? stored.logos,
      fotos_exemplo: stored.fotosExemplo,
      logos_padrao: stored.logosPadrao,
    },
  };
}

// Saves the document as TEXT in the data/mock.json file — the mock's
// save file, and now its ONLY storage (no SQLite anywhere). The HTTP
// server wires JsonDatabase.onSaveDocument to the actual file write.
// Returns the document it saved.
export async function persistMockDocument(
  ctx: Ctx,
  logoImages?: Record<string, MockLogoImage>,
  extras?: MockExtras,
): Promise<MockDocument> {
  const db = ctx.db();
  // As seções só-do-JSON acompanham o banco em memória: o que o
  // chamador passar de novo substitui; o resto é carregado adiante.
  if (logoImages) db.extras.logos = { ...logoImages };
  if (extras?.catalogos) {
    db.extras.catalogos = extras.catalogos as Record<string, unknown>;
  }
  if (extras?.padroes) db.extras.padroes = extras.padroes;
  if (extras?.fotosExemplo) db.extras.fotosExemplo = { ...extras.fotosExemplo };
  if (extras?.logosPadrao) db.extras.logosPadrao = { ...extras.logosPadrao };
  const doc = await buildMockDocument(ctx, logoImages, extras);
  db.saveDocumentText(JSON.stringify(doc, null, 2));
  return doc;
}

// persistMockDocument that never breaks the flow that triggered it
// (seeds, logo upload): the snapshot is refreshed again on the next
// read anyway.
export async function persistMockDocumentQuiet(ctx: Ctx): Promise<void> {
  try {
    await persistMockDocument(ctx);
  } catch {
    // The working tables are the source of the next rebuild.
  }
}

// Records a freshly uploaded banner logo INSIDE the JSON document, as
// base64 text — the image is saved in the mock the same way it
// arrived: as text.
export async function recordMockLogo(
  ctx: Ctx,
  storeId: string,
  mime: string,
  base64: string,
): Promise<void> {
  const images = (await storedSections(ctx)).logos;
  images[storeId] = { mime, base64 };
  await persistMockDocument(ctx, images);
}

// ── Import: an incoming JSON text replaces the whole state ─────────

function asRecord(value: unknown): Record<string, unknown> | null {
  return value && typeof value === "object" && !Array.isArray(value)
    ? (value as Record<string, unknown>)
    : null;
}

function asArray(value: unknown): Array<Record<string, unknown>> {
  if (!Array.isArray(value)) return [];
  return value.filter(
    (v): v is Record<string, unknown> => asRecord(v) !== null,
  );
}

function str(
  rec: Record<string, unknown>,
  key: string,
  fallback: string,
): string {
  const v = rec[key];
  return typeof v === "string" ? v : fallback;
}

function strOrNull(
  rec: Record<string, unknown>,
  key: string,
): string | null {
  const v = rec[key];
  return typeof v === "string" ? v : null;
}

function num(
  rec: Record<string, unknown>,
  key: string,
  fallback: number,
): number {
  const v = rec[key];
  return typeof v === "number" && Number.isFinite(v) ? v : fallback;
}

function numOrNull(
  rec: Record<string, unknown>,
  key: string,
): number | null {
  const v = rec[key];
  return typeof v === "number" && Number.isFinite(v) ? v : null;
}

function bool(
  rec: Record<string, unknown>,
  key: string,
  fallback: boolean,
): boolean {
  const v = rec[key];
  return typeof v === "boolean" ? v : fallback;
}

function boolOrNull(
  rec: Record<string, unknown>,
  key: string,
): boolean | null {
  const v = rec[key];
  return typeof v === "boolean" ? v : null;
}

function dateOrNull(
  rec: Record<string, unknown>,
  key: string,
): Date | null {
  const v = rec[key];
  if (typeof v !== "string") return null;
  const d = new Date(v);
  return Number.isNaN(d.getTime()) ? null : d;
}

function oneOf<T extends string>(
  rec: Record<string, unknown>,
  key: string,
  allowed: readonly T[],
  fallback: T,
): T {
  const v = rec[key];
  return typeof v === "string" && (allowed as readonly string[]).includes(v)
    ? (v as T)
    : fallback;
}

// Validates the parsed JSON as a mock document. Throws a PT error the
// admin can act on when the text is not a mock document at all.
export function parseMockDocument(parsed: unknown): MockDocument {
  const root = asRecord(parsed);
  if (!root) {
    throw new Error("O texto não é um JSON de mock válido (esperado um objeto).");
  }
  const lojas = asArray(root["lojas"]);
  const usuarios = asArray(root["usuarios"]);
  const anuncios = asArray(root["anuncios"]);
  if (lojas.length === 0 && usuarios.length === 0 && anuncios.length === 0) {
    throw new Error(
      "O JSON não parece um documento do mock: faltam as listas de lojas, usuários e anúncios.",
    );
  }
  const imagensRec = asRecord(root["imagens"]);
  const parseImageMap = (
    rec: Record<string, unknown> | null,
  ): Record<string, MockLogoImage> => {
    const out: Record<string, MockLogoImage> = {};
    if (rec) {
      for (const [key, value] of Object.entries(rec)) {
        const img = asRecord(value);
        if (img && typeof img["base64"] === "string") {
          out[key] = {
            mime:
              typeof img["mime"] === "string"
                ? img["mime"]
                : typeof img["mime_type"] === "string"
                  ? img["mime_type"]
                  : "image/png",
            base64: img["base64"],
          };
        }
      }
    }
    return out;
  };
  const logos = parseImageMap(
    imagensRec ? asRecord(imagensRec["logos_personalizados"]) : null,
  );
  const fotosExemplo = parseImageMap(
    imagensRec ? asRecord(imagensRec["fotos_exemplo"]) : null,
  );
  const logosPadrao = parseImageMap(
    imagensRec ? asRecord(imagensRec["logos_padrao"]) : null,
  );
  return {
    versao: 1,
    atualizado_em:
      typeof root["atualizado_em"] === "string"
        ? root["atualizado_em"]
        : new Date().toISOString(),
    configuracoes: asRecord(root["configuracoes"]) ?? {},
    lojas,
    usuarios,
    credenciais: asArray(root["credenciais"]),
    solicitacoes_credencial: asArray(root["solicitacoes_credencial"]),
    anuncios,
    catalogos: parseCatalogs(root["catalogos"]),
    padroes: asRecord(root["padroes"]),
    imagens: { logos_personalizados: logos, fotos_exemplo: fotosExemplo, logos_padrao: logosPadrao },
  };
}

// REPLACES the whole mock state with the imported document: every
// working table is rewritten from the JSON, and each base64 logo is
// decoded back into blob storage so the banners render again. The
// document itself is then re-saved (normalized) as the mock's file.
export async function applyMockDocument(
  ctx: Ctx,
  doc: MockDocument,
): Promise<MockCounts> {
  const db = ctx.db<typeof schema>();
  const now = new Date();

  await db.delete(schema.ads);
  await db.delete(schema.credentialRequests);
  await db.delete(schema.userPermissions);
  await db.delete(schema.userCredentials);
  await db.delete(schema.stores);

  for (const r of doc.lojas) {
    await db.insert(schema.stores).values({
      id: str(r, "id", ""),
      name: str(r, "name", "Loja"),
      tagline: str(r, "tagline", ""),
      theme: oneOf(r, "theme", schema.BANNER_THEMES, "preto"),
      logo: oneOf(r, "logo", schema.BANNER_LOGOS, "exemplo"),
      customLogoKey: strOrNull(r, "custom_logo_key"),
      managerUsername: str(r, "manager_username", ""),
      managerEmail: strOrNull(r, "manager_email"),
      managerDisabled: bool(r, "manager_disabled", false),
      active: bool(r, "active", true),
      inactiveReason: strOrNull(r, "inactive_reason"),
      photoLimitPerAd: num(r, "photo_limit_per_ad", 50),
      photoLimitMax: num(r, "photo_limit_max", 50),
      aiConfidenceThreshold: num(r, "ai_confidence_threshold", 0.65),
      updatedAt: dateOrNull(r, "updated_at") ?? now,
    });
  }

  for (const r of doc.usuarios) {
    await db.insert(schema.userPermissions).values({
      storeId: str(r, "store_id", "uniao"),
      username: str(r, "username", ""),
      email: strOrNull(r, "email"),
      createAds: bool(r, "create_ads", false),
      publishAds: bool(r, "publish_ads", false),
      changePrice: bool(r, "change_price", false),
      editIdentity: bool(r, "edit_identity", false),
      editBanner: bool(r, "edit_banner", false),
      editMargin: bool(r, "edit_margin", false),
      editPhotoLimit: bool(r, "edit_photo_limit", false),
      editAiThreshold: bool(r, "edit_ai_threshold", false),
      validatePrice: bool(r, "validate_price", false),
      viewReports: bool(r, "view_reports", false),
      updatedAt: dateOrNull(r, "updated_at") ?? now,
    });
  }

  // Credentials: the imported hashes become the ones the login
  // validates against — importing a document is also how a password
  // hash is inserted or removed in the mock.
  for (const r of doc.credenciais) {
    const username = str(r, "username", "");
    if (!username) continue;
    await db.insert(schema.userCredentials).values({
      username,
      storeId: strOrNull(r, "store_id"),
      role: oneOf(r, "papel", ["admin", "comum"] as const, "comum"),
      passwordHash: str(r, "senha_hash", ""),
      updatedAt: dateOrNull(r, "updated_at") ?? now,
    });
  }

  for (const r of doc.solicitacoes_credencial) {
    const id = numOrNull(r, "id");
    await db.insert(schema.credentialRequests).values({
      ...(id !== null ? { id } : {}),
      storeId: str(r, "store_id", "uniao"),
      username: str(r, "username", ""),
      kind: oneOf(r, "kind", ["senha", "login"] as const, "senha"),
      newUsername: strOrNull(r, "new_username"),
      status: oneOf(
        r,
        "status",
        ["aguardando_aprovacao", "concluida", "recusada"] as const,
        "aguardando_aprovacao",
      ),
      createdAt: dateOrNull(r, "created_at") ?? now,
      resolvedAt: dateOrNull(r, "resolved_at"),
    });
  }

  for (const r of doc.anuncios) {
    const id = numOrNull(r, "id");
    await db.insert(schema.ads).values({
      ...(id !== null ? { id } : {}),
      storeId: str(r, "store_id", "uniao"),
      title: str(r, "title", "Anúncio"),
      photoKey: strOrNull(r, "photo_key"),
      price: numOrNull(r, "price"),
      stock: numOrNull(r, "stock"),
      sku: strOrNull(r, "sku"),
      barcode: strOrNull(r, "barcode"),
      partNumber: strOrNull(r, "part_number"),
      oemCode: strOrNull(r, "oem_code"),
      mlId: strOrNull(r, "ml_id"),
      stage: oneOf(r, "stage", schema.AD_STAGES, "fotos"),
      notes: strOrNull(r, "notes"),
      templateVersion: numOrNull(r, "template_version"),
      templateEnabled: boolOrNull(r, "template_enabled"),
      templateRepublishedAt: dateOrNull(r, "template_republished_at"),
      marketPrice: numOrNull(r, "market_price"),
      mlSyncStatus:
        r["ml_sync_status"] === "sincronizado" ||
        r["ml_sync_status"] === "falhou"
          ? r["ml_sync_status"]
          : null,
      mlSyncMessage: strOrNull(r, "ml_sync_message"),
      createdAt: dateOrNull(r, "created_at") ?? now,
      updatedAt: dateOrNull(r, "updated_at") ?? now,
    });
  }

  // Configurações (single row id = 1): fields present in the document
  // overwrite; absent fields keep the values already on file.
  const c = doc.configuracoes;
  if (Object.keys(c).length > 0) {
    const existing = await db
      .select()
      .from(schema.appSettings)
      .where(eq(schema.appSettings.id, 1))
      .limit(1);
    const patch: Partial<typeof schema.appSettings.$inferInsert> = {
      updatedAt: now,
    };
    if (typeof c["cadastro_start_field"] === "string")
      patch.cadastroStartField = oneOf(
        c,
        "cadastro_start_field",
        schema.CADASTRO_START_FIELDS,
        "fotos",
      );
    if (typeof c["appearance"] === "string")
      patch.appearance = oneOf(c, "appearance", schema.APPEARANCE_MODES, "branco");
    if (typeof c["ad_template_enabled"] === "boolean")
      patch.adTemplateEnabled = c["ad_template_enabled"];
    if (typeof c["ad_template_html"] === "string" || c["ad_template_html"] === null)
      patch.adTemplateHtml = (c["ad_template_html"] as string | null) ?? null;
    if (typeof c["ad_template_version"] === "number")
      patch.adTemplateVersion = c["ad_template_version"];
    if (typeof c["sales_fee_percent"] === "number")
      patch.salesFeePercent = c["sales_fee_percent"];
    // Paginação da lista de cards: page_size é 10, 20 ou 50.
    // Compatibilidade: documentos antigos traziam publications_count
    // (5/10/20) — 20 e 50 valem como estão; qualquer outro valor cai
    // no padrão 10.
    const rawPageSize =
      typeof c["page_size"] === "number"
        ? (c["page_size"] as number)
        : typeof c["publications_count"] === "number"
          ? (c["publications_count"] as number)
          : null;
    if (rawPageSize !== null)
      patch.pageSize = (schema.PAGE_SIZES as readonly number[]).includes(
        rawPageSize,
      )
        ? rawPageSize
        : 10;
    // Paginação da análise de preços: price_page_size é 5, 10 ou 15 —
    // uma configuração SEPARADA da lista de cards.
    if (typeof c["price_page_size"] === "number")
      patch.pricePageSize = (
        schema.PRICE_PAGE_SIZES as readonly number[]
      ).includes(c["price_page_size"] as number)
        ? (c["price_page_size"] as number)
        : 10;
    // Paginação dos relatórios: report_page_size é 10, 20 ou 50 —
    // uma terceira configuração SEPARADA, na mesma seção
    // "Paginações"; a lista de relatórios (e esta configuração) só
    // existe para quem tem a liberação view_reports.
    if (typeof c["report_page_size"] === "number")
      patch.reportPageSize = (
        schema.PAGE_SIZES as readonly number[]
      ).includes(c["report_page_size"] as number)
        ? (c["report_page_size"] as number)
        : 10;
    // Paginação da fila de republicação: republish_page_size é 10,
    // 20 ou 50 — uma quarta configuração SEPARADA, na mesma seção
    // "Paginações"; a fila (e esta configuração) só existe para quem
    // tem a liberação edit_identity, e o tamanho é também o lote de
    // cada republicação. Documento antigo não traz a chave: o padrão
    // 10 vale.
    if (typeof c["republish_page_size"] === "number")
      patch.republishPageSize = (
        schema.PAGE_SIZES as readonly number[]
      ).includes(c["republish_page_size"] as number)
        ? (c["republish_page_size"] as number)
        : 10;
    if (typeof c["mock_enabled"] === "boolean")
      patch.mockEnabled = c["mock_enabled"];
    if (typeof c["api_endpoint"] === "string" || c["api_endpoint"] === null)
      patch.apiEndpoint = (c["api_endpoint"] as string | null) ?? null;
    if (typeof c["mock_endpoint"] === "string" || c["mock_endpoint"] === null)
      patch.mockEndpoint = (c["mock_endpoint"] as string | null) ?? null;
    if (existing.length === 0) {
      await db.insert(schema.appSettings).values({ id: 1, ...patch });
    } else {
      await db
        .update(schema.appSettings)
        .set(patch)
        .where(eq(schema.appSettings.id, 1));
    }
  }

  // Images: decode each base64 logo back into blob storage and point
  // its store at the restored blob — the banner renders from the very
  // bytes that travelled inside the JSON text.
  for (const [storeId, image] of Object.entries(
    doc.imagens.logos_personalizados,
  )) {
    const bytes = Buffer.from(image.base64, "base64");
    if (bytes.length === 0) continue;
    const key = `banner/logo-custom-${storeId}`;
    await ctx.blobs.put(key, bytes, { contentType: image.mime });
    await db
      .update(schema.stores)
      .set({ customLogoKey: key, updatedAt: now })
      .where(eq(schema.stores.id, storeId));
  }

  // Photos and default logos: decode the base64 into blob storage
  // under the same keys the real API uses in its `arquivos` table —
  // GET /blobs/fotos/<photo_key> and /blobs/logos-padrao/<lojaId>
  // serve the very bytes that travelled inside the JSON text.
  for (const [key, image] of Object.entries(doc.imagens.fotos_exemplo)) {
    const bytes = Buffer.from(image.base64, "base64");
    if (bytes.length === 0) continue;
    await ctx.blobs.put(`fotos/${key}`, bytes, { contentType: image.mime });
  }
  for (const [key, image] of Object.entries(doc.imagens.logos_padrao)) {
    const bytes = Buffer.from(image.base64, "base64");
    if (bytes.length === 0) continue;
    await ctx.blobs.put(`logos-padrao/${key}`, bytes, {
      contentType: image.mime,
    });
  }

  const saved = await persistMockDocument(
    ctx,
    doc.imagens.logos_personalizados,
    {
      catalogos: doc.catalogos,
      padroes: doc.padroes,
      fotosExemplo: doc.imagens.fotos_exemplo,
      logosPadrao: doc.imagens.logos_padrao,
    },
  );
  return mockCounts(saved);
}
