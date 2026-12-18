// Tipos do protocolo REST (etapa 32).
//
// Antes, estes tipos vinham dos schemas Zod do mock TypeScript
// (server/src/actions.ts) — o front era tipado pelo mock. Agora o contrato
// é este arquivo: os mesmos nomes de campo (snake_case) e os mesmos
// formatos que a API C# devolve. `api` (em ./client.ts) implementa estes
// tipos chamando as rotas REST; nada aqui depende do mock.
//
// Convenção: os nomes dos campos são os do JSON (snake_case). Os
// argumentos das chamadas usam camelCase no código (storeId, photoKey…)
// e o cliente converte as chaves do corpo para snake_case ao enviar.

export type Stage =
  | "fotos"
  | "cadastro"
  | "revisao"
  | "publicado"
  | "pausado"
  | "finalizado";

export type ListSort =
  | "recentes"
  | "preco_crescente"
  | "preco_decrescente"
  | "nome_az"
  | "nome_za";

export interface Ad {
  id: number;
  title: string;
  photo_key: string | null;
  price: number | null;
  stock: number | null;
  sku: string | null;
  barcode: string | null;
  part_number: string | null;
  oem_code: string | null;
  ml_id: string | null;
  stage: Stage;
  notes: string | null;
  template_version: number | null;
  template_enabled: boolean | null;
  template_outdated: boolean;
  template_republished_at: string | null;
  market_price: number | null;
  ml_sync_status: "sincronizado" | "falhou" | null;
  ml_sync_message: string | null;
  created_at: string;
  updated_at: string;
  condition: string;
  catalog_product_id: string;
  catalog_listing: boolean;
  visits: number;
  sales_count: number;
}

export interface ListAdsResponse {
  ads: Ad[];
  counts: Record<string, number>;
  total: number;
  filtered_total: number;
  offset: number;
  limit: number;
}

export interface ReportResponse {
  ads: Ad[];
  total: number;
}

export interface RepublishResult {
  id: number;
  republished: boolean;
  message: string;
}

export interface RepublishResponse {
  results: RepublishResult[];
  republished_count: number;
  template_version: number;
}

export interface Store {
  id: string;
  name: string;
  tagline: string;
  theme: "preto" | "amarelo" | "branco";
  logo: "exemplo" | "personalizado" | "sem-logo";
  custom_logo_url: string | null;
  manager_username: string;
  manager_email: string | null;
  manager_disabled: boolean;
  active: boolean;
  inactive_reason: string | null;
  members: string[];
  user_count: number;
  user_limit: number;
  ml_requests_per_second_override: number | null;
  ml_max_concurrent_override: number | null;
  plan: "basic" | "medium" | "complete";
}

export interface Banner {
  store_id: string;
  store_name: string;
  tagline: string;
  theme: "preto" | "amarelo" | "branco";
  logo: "exemplo" | "personalizado" | "sem-logo";
  custom_logo_url: string | null;
}

export interface UserPermissions {
  username: string;
  email: string | null;
  create_ads: boolean;
  publish_ads: boolean;
  change_price: boolean;
  edit_identity: boolean;
  edit_banner: boolean;
  edit_margin: boolean;
  edit_photo_limit: boolean;
  edit_ai_threshold: boolean;
  validate_price: boolean;
  view_reports: boolean;
  answer_questions: boolean;
  use_answer_suggestion: boolean;
  connect_mercado_livre: boolean;
  use_barcode_lookup: boolean;
  use_catalog_dispute: boolean;
  use_ai_photo: boolean;
  connection_method: "google" | "password";
  second_factor: "none" | "totp" | "passkey";
}

export interface SignupOptions {
  google_sso_available: boolean;
}

export interface PaymentVerification {
  paid: boolean;
  email: string;
  plan: string;
}

export interface SignupResponse {
  ok: boolean;
  company_id: string;
  company_name: string;
  username: string;
  email: string;
  plan: string;
  connection_method: string;
  second_factor: string;
  keycloak_provisioned: boolean;
  google_sso_available: boolean;
}

export interface UserPermissionsResponse {
  users: UserPermissions[];
  user_limit: number;
  total_users: number;
}

export interface CredentialRequest {
  id: number;
  store_id: string;
  username: string;
  kind: string;
  new_username: string | null;
  status: string;
  created_at: string;
}

export interface AppSettings {
  cadastro_start_field: "fotos" | "codigo_barras" | "sku";
  appearance: "branco" | "preto";
  ad_template: { enabled: boolean; html: string; version: number };
  sales_fee_percent: number;
  photo_limit_per_ad: number;
  photo_limit_max: number;
  ai_confidence_threshold: number;
  pagination: {
    page_size: number;
    price_page_size: number;
    report_page_size: number;
    republish_page_size: number;
    catalog_page_size: number;
  };
  // Só o admin da plataforma recebe os limites de consultas ao
  // Mercado Livre; para o usuário da loja vem null.
  ml_rate_limits: {
    requests_per_second_per_company: number | null;
    max_concurrent_per_company: number | null;
    max_concurrent_requests: number | null;
    default_requests_per_second_per_company: number;
    default_max_concurrent_per_company: number;
    default_max_concurrent_requests: number;
  } | null;
}

export interface Integration {
  api_base_url: string | null;
  keycloak_url: string;
  redis_enabled: boolean;
  mode: "real";
}

export interface HandshakeStep {
  key: string;
  label: string;
  status: "ok" | "mock" | "falhou" | "pulado";
  detail: string;
}

export interface SystemStatus {
  mode: "real";
  steps: HandshakeStep[];
}

export interface LookupProduct {
  title: string;
  vehicle: string;
  years: string;
  side: string;
  condition: string;
  part_number: string;
  oem: string;
  price: number;
  stock: number;
  sku: string;
  barcode: string;
  photo_key: string | null;
}

export interface PriceAnalysisItem {
  id: number;
  title: string;
  photo_key: string | null;
  ml_id: string | null;
  active: boolean;
  price: number;
  market_price: number;
  band_min: number;
  band_max: number;
  comparables: number;
  deviation_pct: number;
  status: "ok" | "acima" | "abaixo";
  ml_sync_status: "sincronizado" | "falhou" | null;
  ml_sync_message: string | null;
}

export interface PriceAnalysisResponse {
  items: PriceAnalysisItem[];
  summary: {
    total: number;
    wrong: number;
    above: number;
    below: number;
    ok: number;
    catalog_total: number;
  };
}

export interface Me {
  username: string;
  role: "admin" | "comum";
  store_id: string | null;
  email: string | null;
}

// ── MVP Mercado Livre: disputa de catálogo, revisão de preço, perguntas ──

export interface CatalogSheet {
  catalog_product_id: string;
  title: string;
  photo_key: string;
  condition: string;
  part_number: string;
  oem_code: string;
  attributes: string;
  catalog_listing: boolean;
}

export interface CatalogSheetSearchResponse {
  sheets: CatalogSheet[];
  total: number;
  offset: number;
  limit: number;
  local_integration: boolean;
}

export interface Competition {
  ad_id: number;
  catalog_product_id: string;
  status: "winning" | "competing" | "sharing_first_place" | "listed";
  price_to_win: number | null;
  current_price: number;
  visit_share: number;
  competitors_sharing_first_place: number;
  boosts: string[];
  winner_seller: string;
  winner_price: number | null;
  read_at: string;
}

export interface PriceQueueItem {
  id: number;
  title: string;
  photo_key: string;
  ml_id: string;
  condition: string;
  catalog_listing: boolean;
  price: number;
  severity: "high" | "attention" | "ok";
  reason: string;
  suggested_price: number | null;
  competition: Competition | null;
  days_published: number;
  visits: number;
  questions: number;
  sales_count: number;
}

export interface PriceQueuesResponse {
  catalog_queue: PriceQueueItem[];
  review_queue: PriceQueueItem[];
  local_integration: boolean;
}

export interface BuyerQuestion {
  id: number;
  ad_id: number;
  ad_title: string;
  photo_key: string;
  buyer_username: string;
  question_text: string;
  status: "pending" | "answered";
  created_at: string;
  answer_text: string;
  answered_by: string;
  answer_source: string;
  answered_at: string | null;
}

export interface QuestionsResponse {
  questions: BuyerQuestion[];
  total: number;
  pending: number;
}

export interface AnswerSuggestion {
  suggestion: string;
  confidence: number;
  kind: string;
  human_only: boolean;
  note: string;
}

// Conexão da loja com o Mercado Livre (OAuth). Nunca traz token:
// só status, apelido da conta e datas.
export interface MlImportStatus {
  id: number;
  status: "running" | "done" | "error" | string;
  total_items: number;
  imported_items: number;
  message: string;
  started_at: string;
  finished_at: string | null;
}

export interface MlConnectionStatus {
  local_integration: boolean;
  connected: boolean;
  status: "connected" | "needs_reconnect" | "disconnected" | string;
  nickname: string;
  ml_user_id: number;
  connected_by: string;
  connected_at: string | null;
  last_sync_at: string | null;
  last_error: string;
  latest_import: MlImportStatus | null;
}
