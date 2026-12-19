import { SESSION_KEY, readStoredSession, setFailureNoticeText } from "./space-sdk/client";
import { actionFields } from "./space-sdk/fields";
import { api, type ApiRequest } from "../api/client";
import type {
  AppSettings as ApiAppSettings,
  Banner as ApiBanner,
  LookupProduct as ApiLookupProduct,
  Store as ApiStore,
  UserPermissions as ApiUserPermissions,
} from "../api/types";
import logoIstranhu from "../assets-base64/logo-istranhu";
import logoUniao from "../assets-base64/logo-uniao";
import { STAGES, type Stage } from "../components/shared";

setFailureNoticeText(() => "Algo deu errado ao salvar. Tente de novo.");

export const FIELDS = actionFields();

export type Banner = ApiBanner;
export type BannerLogo = Banner["logo"];
export type StartField = ApiAppSettings["cadastro_start_field"];
export type Appearance = ApiAppSettings["appearance"];
export type AdTemplate = ApiAppSettings["ad_template"];
export type UserPermissions = ApiUserPermissions;
export type AppSettings = ApiAppSettings;
export type Store = ApiStore;
export type LookupProduct = ApiLookupProduct;

export type PermissionPatch = Omit<
  ApiRequest<typeof api, "updateUserPermissions">,
  "storeId"
>;

export type Page = "home" | "signup" | "dashboard" | "registration" | "settings" | "prices" | "questions" | "reports" | "republish";

export type UserRole = "admin" | "comum";

export type SessionUser = {
  username: string;
  firstName?: string | null;
  role: UserRole;
  storeId: string | null;

  token: string | null;
  refreshToken?: string | null;
  expiresAt?: number | null;

  idToken: string | null;
};

export { SESSION_KEY };

export function readSession(): SessionUser | null {
  const stored = readStoredSession();
  if (!stored || !stored.username) return null;

  return {
    username: stored.username,
    firstName: stored.firstName ?? null,
    role: stored.role,
    storeId: stored.storeId,
    token: stored.token,
    refreshToken: stored.refreshToken ?? null,
    expiresAt: stored.expiresAt ?? null,
    idToken: stored.idToken ?? null,
  };
}

export function permissionsFor(
  users: UserPermissions[],
  username: string,
): UserPermissions {
  return (
    users.find((u) => u.username === username) ?? {
      username: username as UserPermissions["username"],
      email: null,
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
      answer_questions: false,
      use_answer_suggestion: false,
      connect_mercado_livre: false,
      use_barcode_lookup: false,
      use_catalog_dispute: false,
      use_ai_photo: false,
      connection_method: "password",
      second_factor: "none",
    }
  );
}

export const START_FIELDS: Array<{
  key: StartField;
  label: string;
  hint: string;
}> = [
  {
    key: "fotos",
    label: "Fotos (com análise da foto)",
    hint: "Fluxo completo em 6 etapas: a IA lê a foto para identificar a peça, pesquisar o preço e o nº da peça.",
  },
  {
    key: "codigo_barras",
    label: "Código de barras (consulta direta)",
    hint: "Fluxo curto: digita ou lê o código e a consulta simples já traz os dados da peça — sem analisar a foto. A foto entra só para preencher o anúncio.",
  },
  {
    key: "sku",
    label: "SKU (consulta direta)",
    hint: "Fluxo curto: digita o SKU e a consulta simples já traz os dados da peça — sem analisar a foto. A foto entra só para preencher o anúncio.",
  },
];

export const DEFAULT_AD_TEMPLATE: AdTemplate = {
  enabled: true,
  version: 1,
  html: [
    '<div style="font-family: Arial, Helvetica, sans-serif; color: #1a1a1e; max-width: 760px; margin: 0 auto;">',
    '  <div style="background: #1a1a1e; color: #ffcc00; padding: 14px 18px; border-radius: 8px 8px 0 0;">',
    '    <p style="margin: 0; font-size: 20px; font-weight: bold; letter-spacing: 0.5px;">UNIÃO AUTO PEÇAS</p>',
    '    <p style="margin: 2px 0 0; font-size: 12px; color: #f5f4f0;">Peças com procedência · Vendedor Allef</p>',
    "  </div>",
    '  <div style="border: 1px solid #e4e1d8; border-top: none; padding: 16px 18px; font-size: 14px; line-height: 1.55;">',
    "    {{descricao}}",
    "  </div>",
    '  <div style="border: 1px solid #e4e1d8; border-top: none; padding: 16px 18px; font-size: 13px; line-height: 1.55;">',
    '    <p style="margin: 0 0 8px; font-size: 14px; font-weight: bold;">FRETE E PRAZOS</p>',
    '    <table style="width: 100%; border-collapse: collapse; font-size: 13px;">',
    '      <tr><th style="text-align: left; border: 1px solid #e4e1d8; background: #f5f4f0; padding: 6px 8px;">Região</th><th style="text-align: left; border: 1px solid #e4e1d8; background: #f5f4f0; padding: 6px 8px;">Prazo estimado</th><th style="text-align: left; border: 1px solid #e4e1d8; background: #f5f4f0; padding: 6px 8px;">Frete</th></tr>',
    '      <tr><td style="border: 1px solid #e4e1d8; padding: 6px 8px;">Capital e região metropolitana</td><td style="border: 1px solid #e4e1d8; padding: 6px 8px;">1 a 2 dias úteis</td><td style="border: 1px solid #e4e1d8; padding: 6px 8px;">Calculado pelo Mercado Envios</td></tr>',
    '      <tr><td style="border: 1px solid #e4e1d8; padding: 6px 8px;">Interior do estado</td><td style="border: 1px solid #e4e1d8; padding: 6px 8px;">2 a 4 dias úteis</td><td style="border: 1px solid #e4e1d8; padding: 6px 8px;">Calculado pelo Mercado Envios</td></tr>',
    '      <tr><td style="border: 1px solid #e4e1d8; padding: 6px 8px;">Demais regiões do Brasil</td><td style="border: 1px solid #e4e1d8; padding: 6px 8px;">3 a 10 dias úteis</td><td style="border: 1px solid #e4e1d8; padding: 6px 8px;">Calculado pelo Mercado Envios</td></tr>',
    "    </table>",
    '    <p style="margin: 12px 0 0;"><strong>Envio:</strong> postamos em até 1 dia útil após a confirmação do pagamento, em embalagem reforçada e com o código de rastreio no anúncio. Retirada na loja disponível sem custo — combine pelo chat.</p>',
    '    <p style="margin: 8px 0 0;"><strong>Garantia:</strong> garantia de 90 dias contra defeitos. Guarde a embalagem e a etiqueta da peça para qualquer troca.</p>',
    '    <p style="margin: 8px 0 0;"><strong>Pagamento:</strong> pelo Mercado Pago — cartão de crédito, Pix ou boleto, com a compra protegida pelo Mercado Livre.</p>',
    '    <p style="margin: 8px 0 0;"><strong>Devoluções:</strong> você tem 7 dias corridos após o recebimento para devolver a peça sem uso, na embalagem original e com a etiqueta. A peça passa por conferência e o reembolso segue as regras do Mercado Livre.</p>',
    '    <p style="margin: 8px 0 0;"><strong>Peças usadas:</strong> peças usadas podem conter marcas de uso e detalhes de desgaste — sempre mostrados nas fotos e descritos no anúncio. O que você vê é o que você recebe.</p>',
    "  </div>",
    '  <div style="background: #f5f4f0; border: 1px solid #e4e1d8; border-top: none; border-radius: 0 0 8px 8px; padding: 12px 18px; font-size: 12px; color: #6f6a5e;">',
    "    <p style=\"margin: 0;\">Em caso de dúvida sobre a aplicação, chame no chat antes de comprar — respondemos rápido e conferimos a peça com você.</p>",
    "  </div>",
    "</div>",
  ].join("\n"),
};

export function escapeHtml(text: string): string {
  return text
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;");
}

export function buildAdHtml(template: AdTemplate, descriptionText: string): string {
  const inner = escapeHtml(descriptionText).replace(/\n/g, "<br>\n");
  return template.html.split("{{descricao}}").join(inner);
}

export function suggestedAdText(f: {
  title: string;
  vehicle: string;
  years: string;
  side: string;
  condition: string;
  details: string;
  partNumber: string;
  oem: string;
}): string {
  const parts = [
    f.title || "Anúncio sem título",
    `Peça ${f.condition.toLowerCase()} para ${f.vehicle || "o veículo indicado"} ${f.years}, lado ${f.side.toLowerCase()}. Conferida e revisada pela nossa equipe antes de entrar no anúncio — você recebe exatamente a peça das fotos.`,
    f.details ? `Detalhes da peça: ${f.details}` : "",
    f.condition === "Usado"
      ? "Peça usada: pode conter marcas leves de uso e detalhes de desgaste, sempre mostrados nas fotos — confira todas antes de fechar a compra. O que você vê é o que você recebe."
      : "",
    f.partNumber
      ? `Nº da peça: ${f.partNumber}${f.oem ? ` · ${f.oem}` : ""}. Confira o número na sua peça antes de fechar a compra — na dúvida, chame no chat que conferimos com você.`
      : "Na dúvida sobre a aplicação, chame no chat antes de comprar que conferimos a peça com você.",
  ].filter(Boolean);
  return `${parts.join("\n\n")}\n\nVendedor Allef`;
}

export const DEFAULT_BANNER: Banner = {
  store_id: "01a28b99-2802-7002-8000-000000000002",
  store_name: "União Auto Peças",
  tagline: "Painel de anúncios · Mercado Livre",
  theme: "preto",
  logo: "exemplo",
  custom_logo_url: null,
};

export function storeDefaultLogo(storeId: string): string {
  return storeId === "01a28b99-2803-7003-8000-000000000003" ? logoIstranhu : logoUniao;
}

export const BANNER_BAR_CLASS =
  "bg-[var(--banner-bg)] text-[var(--banner-text)] border-[var(--banner-border)]";

export function bannerLogoSrc(banner: Banner): string | null {
  if (banner.logo === "sem-logo") return null;
  if (banner.logo === "personalizado" && banner.custom_logo_url)
    return banner.custom_logo_url;
  return storeDefaultLogo(banner.store_id);
}

export function storeLogoSrc(store: Store): string | null {
  if (store.logo === "sem-logo") return null;
  if (store.logo === "personalizado" && store.custom_logo_url)
    return store.custom_logo_url;
  return storeDefaultLogo(store.id);
}

export const LOGO_SIZE_PX = 48;
export const LOGO_CLASS =
  "h-12 w-12 shrink-0 rounded-lg bg-black object-contain ring-1 ring-black/20";

export const STAGE_ORDER: Stage[] = STAGES.map((s) => s.key);

export function nextStage(stage: Stage): Stage | null {
  if (stage === "pausado") return "publicado";
  const idx = STAGE_ORDER.indexOf(stage);
  if (idx < 0 || idx >= 4) return null;
  return STAGE_ORDER[idx + 1] ?? null;
}
