// Per-user permissions ("liberações") of one store: the permission set
// shape, the built-in defaults per store, and the row <-> set mapping.
//
// SEEING the ads is NOT a release: every user of a store sees its ads —
// that is the minimum of the tool. The releases below are all about
// EDITING and acting: registering, publishing, changing prices, the
// identity, the banner, the margin and the function limits. The
// platform admin holds every function. Each store has ONE super
// user of control (its manager) — banner, price, identity, margin and
// the rest of his functions — and the super user releases inside his
// store, only what he holds himself; if he loses a function, the
// releases he made of it fall too (the cascade in
// updateUserPermissions, in actions.ts). Defaults served when a user
// has no saved row yet, per store: in União, jordao has no editing
// release and otavio — União's super user — can register, list and
// publish (no prices) and see the reports; in Istranhu, douglas —
// its super user — can change the banner and see the reports, and
// joao has nothing released. Mock for the
// MVP — enforced by the front-end only.

import { userPermissions } from "./schema";

export type PermissionSet = {
  create_ads: boolean;
  publish_ads: boolean;
  change_price: boolean;
  edit_identity: boolean;
  edit_banner: boolean;
  edit_margin: boolean;
  // Changing the photo count per ad (down from the admin's ceiling)
  // and the vision-AI accuracy index — both released by the platform
  // admin to the store's super user, who may only touch the limits
  // while he holds the matching release.
  edit_photo_limit: boolean;
  edit_ai_threshold: boolean;
  // Seeing the price-validation button (Análise de preços): an
  // ordinary release, off until the store's super user grants it (and
  // he only grants what he holds himself). (There is NO publications
  // release: the publications listing was removed from the home
  // screen — the ads cards list there is part of the Painel for
  // everyone who can view the ads.)
  validate_price: boolean;
  // Seeing the Relatórios screen: unlike the ads, the reports ARE a
  // released function — the button and the page only appear for
  // whoever holds this release, and the reports pagination setting
  // in Configurações follows it. The stores' super users hold it by
  // default (see PERMISSION_DEFAULTS below).
  view_reports: boolean;
};

export const ALL_PERMISSIONS: PermissionSet = {
  create_ads: true,
  publish_ads: true,
  change_price: true,
  edit_identity: true,
  edit_banner: true,
  edit_margin: true,
  edit_photo_limit: true,
  edit_ai_threshold: true,
  validate_price: true,
  view_reports: true,
};

export const NO_PERMISSIONS: PermissionSet = {
  create_ads: false,
  publish_ads: false,
  change_price: false,
  edit_identity: false,
  edit_banner: false,
  edit_margin: false,
  edit_photo_limit: false,
  edit_ai_threshold: false,
  validate_price: false,
  view_reports: false,
};

// A user registered later starts with NO editing release — he sees
// the ads like everyone; the store's super user releases the rest.
export const NEW_USER_DEFAULTS: PermissionSet = {
  create_ads: false,
  publish_ads: false,
  change_price: false,
  edit_identity: false,
  edit_banner: false,
  edit_margin: false,
  edit_photo_limit: false,
  edit_ai_threshold: false,
  validate_price: false,
  view_reports: false,
};

export const STORE_BUILTIN_USERS: Record<string, string[]> = {
  uniao: ["jordao", "otavio"],
  istranhu: ["douglas", "joao"],
};

// The built-in users' registration e-mails (given by the owner). An
// e-mail is required in EVERY registration flow; a saved row's e-mail
// wins over this default.
export const BUILTIN_EMAILS: Record<string, Record<string, string>> = {
  uniao: {
    otavio: "otavio@asd.com",
    jordao: "jordao@asd.com",
  },
  istranhu: {
    douglas: "douglas@istranhu.com",
    joao: "joao@istranhu.com",
  },
};

export const PERMISSION_DEFAULTS: Record<
  string,
  Record<string, PermissionSet>
> = {
  uniao: {
    jordao: { ...NEW_USER_DEFAULTS },
    otavio: {
      create_ads: true,
      publish_ads: true,
      change_price: false,
      edit_identity: false,
      edit_banner: false,
      edit_margin: false,
      edit_photo_limit: false,
      edit_ai_threshold: false,
      validate_price: false,
      view_reports: true,
    },
  },
  istranhu: {
    douglas: {
      create_ads: false,
      publish_ads: false,
      change_price: false,
      edit_identity: false,
      edit_banner: true,
      edit_margin: false,
      edit_photo_limit: false,
      edit_ai_threshold: false,
      validate_price: false,
      view_reports: true,
    },
    joao: { ...NO_PERMISSIONS },
  },
};

// Hard cap of users per store for the MVP. The store's super user
// registers new users until this limit is reached.
export const MAX_USERS_PER_STORE = 10;

export type UserPermissionsRow = typeof userPermissions.$inferSelect;

// The drizzle column shape of a permission set — every insert/update
// of a user_permissions row spreads this instead of repeating the
// nine columns.
export type PermissionColumns = {
  createAds: boolean;
  publishAds: boolean;
  changePrice: boolean;
  editIdentity: boolean;
  editBanner: boolean;
  editMargin: boolean;
  editPhotoLimit: boolean;
  editAiThreshold: boolean;
  validatePrice: boolean;
  viewReports: boolean;
};

export function permissionColumns(p: PermissionSet): PermissionColumns {
  return {
    createAds: p.create_ads,
    publishAds: p.publish_ads,
    changePrice: p.change_price,
    editIdentity: p.edit_identity,
    editBanner: p.edit_banner,
    editMargin: p.edit_margin,
    editPhotoLimit: p.edit_photo_limit,
    editAiThreshold: p.edit_ai_threshold,
    validatePrice: p.validate_price,
    viewReports: p.view_reports,
  };
}

// A user's effective permission set: the saved row's flags where the
// row exists, the given defaults everywhere else.
export function toPermissionSet(
  row: UserPermissionsRow | undefined,
  defaults: PermissionSet,
): PermissionSet {
  return {
    create_ads: row?.createAds ?? defaults.create_ads,
    publish_ads: row?.publishAds ?? defaults.publish_ads,
    change_price: row?.changePrice ?? defaults.change_price,
    edit_identity: row?.editIdentity ?? defaults.edit_identity,
    edit_banner: row?.editBanner ?? defaults.edit_banner,
    edit_margin: row?.editMargin ?? defaults.edit_margin,
    edit_photo_limit: row?.editPhotoLimit ?? defaults.edit_photo_limit,
    edit_ai_threshold: row?.editAiThreshold ?? defaults.edit_ai_threshold,
    validate_price: row?.validatePrice ?? defaults.validate_price,
    view_reports: row?.viewReports ?? defaults.view_reports,
  };
}

// Every registered user of ONE store: its built-in users first, then
// any extra rows the super user created (alphabetical), merged with
// the saved permission rows of that store.
export function registeredStoreUsers(
  storeId: string,
  rows: UserPermissionsRow[],
): Array<{ username: string; email: string | null } & PermissionSet> {
  const mine = rows.filter((r) => r.storeId === storeId);
  const byName = new Map(mine.map((r) => [r.username, r]));
  const builtins = STORE_BUILTIN_USERS[storeId] ?? [];
  const extra = mine
    .map((r) => r.username)
    .filter((n) => !builtins.includes(n))
    .sort();
  return [...builtins, ...extra].map((username) => {
    const row = byName.get(username);
    const d = PERMISSION_DEFAULTS[storeId]?.[username] ?? NEW_USER_DEFAULTS;
    return {
      username,
      email: row?.email ?? BUILTIN_EMAILS[storeId]?.[username] ?? null,
      ...toPermissionSet(row, d),
    };
  });
}
