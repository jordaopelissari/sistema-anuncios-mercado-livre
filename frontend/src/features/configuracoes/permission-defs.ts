// O catálogo de liberações (flags) que o admin/super usuário pode dar
// a um usuário, com o resumo legível do que cada um pode fazer.
import { type UserPermissions } from "../../lib/app-helpers";

export const PERMISSION_DEFS: Array<{
  key:
    | "create_ads"
    | "publish_ads"
    | "change_price"
    | "edit_identity"
    | "edit_banner"
    | "edit_margin"
    | "edit_photo_limit"
    | "edit_ai_threshold"
    | "validate_price"
    | "view_reports"
    | "answer_questions"
    | "use_answer_suggestion"
    | "connect_mercado_livre"
    | "use_barcode_lookup"
    | "use_catalog_dispute"
    | "use_ai_photo";
  field:
    | "createAds"
    | "publishAds"
    | "changePrice"
    | "editIdentity"
    | "editBanner"
    | "editMargin"
    | "editPhotoLimit"
    | "editAiThreshold"
    | "validatePrice"
    | "viewReports"
    | "answerQuestions"
    | "useAnswerSuggestion"
    | "connectMercadoLivre"
    | "useBarcodeLookup"
    | "useCatalogDispute"
    | "useAiPhoto";
  label: string;
  hint: string;
}> = [
  {
    key: "create_ads",
    field: "createAds",
    label: "Cadastrar anúncios",
    hint: "Pode criar anúncio novo pelo botão Novo anúncio.",
  },
  {
    key: "publish_ads",
    field: "publishAds",
    label: "Publicar e mexer nos anúncios",
    hint: "Confirma a publicação no cadastro, edita os anúncios e move de etapa.",
  },
  {
    key: "change_price",
    field: "changePrice",
    label: "Mudar preços",
    hint: "Pode enviar as correções na Análise de preços.",
  },
  {
    key: "edit_identity",
    field: "editIdentity",
    label: "Mudar a identidade visual",
    hint: "Pode editar o HTML da identidade visual dos anúncios.",
  },
  {
    key: "edit_banner",
    field: "editBanner",
    label: "Mudar o banner da loja",
    hint: "Pode trocar o nome da loja, a frase e o logo do banner.",
  },
  {
    key: "edit_margin",
    field: "editMargin",
    label: "Configurar a margem dos relatórios",
    hint: "Pode alterar a porcentagem de taxa de venda usada no relatório de vendas para calcular o ganho real.",
  },
  {
    key: "edit_photo_limit",
    field: "editPhotoLimit",
    label: "Mexer na quantidade de fotos",
    hint: "Pode configurar quantas fotos cada anúncio pode ter — sempre para menos, até o máximo que o admin da ferramenta liberou para a conta (de 2 a 50).",
  },
  {
    key: "edit_ai_threshold",
    field: "editAiThreshold",
    label: "Mexer no índice de acerto da IA",
    hint: "Pode configurar a confiança mínima da IA de visão — abaixo dela, o sistema roda a segunda opinião antes de preencher o anúncio.",
  },
  {
    key: "validate_price",
    field: "validatePrice",
    label: "Validar preços",
    hint: "Vê o botão Análise de preços: disputa de catálogo e revisão de preço dos usados/avulsos. Enviar as correções continua pedindo a liberação “Mudar preços”.",
  },
  {
    key: "answer_questions",
    field: "answerQuestions",
    label: "Responder perguntas",
    hint: "Vê a Central de Perguntas e responde compradores. A resposta é pública e não pode ser editada depois de enviada.",
  },
  {
    key: "use_answer_suggestion",
    field: "useAnswerSuggestion",
    label: "Usar sugestão de resposta (IA)",
    hint: "Pode pedir a sugestão de resposta gerada pelo sistema na Central de Perguntas. A sugestão nunca envia sozinha: a pessoa lê, edita e aprova antes de enviar. Negociação, garantia e estado de peça usada continuam sendo decisão humana.",
  },
  {
    key: "connect_mercado_livre",
    field: "connectMercadoLivre",
    label: "Conectar o Mercado Livre",
    hint: "Pode conectar e desconectar a conta do Mercado Livre da loja e importar os anúncios existentes. Na prática, quem usa é o super usuário da loja, com a liberação dada pelo admin da ferramenta.",
  },
  {
    key: "use_barcode_lookup",
    field: "useBarcodeLookup",
    label: "Cadastrar por código de barras/EAN",
    hint: "Pode cadastrar anúncio consultando pelo código de barras ou EAN da peça. Entra no plano Médio; no Básico, o cadastro é manual ou por SKU.",
  },
  {
    key: "use_catalog_dispute",
    field: "useCatalogDispute",
    label: "Disputa de catálogo (buy box)",
    hint: "Pode publicar ligado à ficha do catálogo e acompanhar a disputa do destaque da página. Entra no plano Médio.",
  },
  {
    key: "use_ai_photo",
    field: "useAiPhoto",
    label: "Cadastrar por foto com IA",
    hint: "Pode cadastrar fotografando a peça, com a identificação feita pela IA. É função de IA: entra só no plano Completo.",
  },
  {
    key: "view_reports",
    field: "viewReports",
    label: "Ver relatórios",
    hint: "Vê o botão Relatórios e abre a tela de relatórios (abertos, publicados, pausados, finalizados e vendas), com a lista paginada e a exportação para PDF e Excel. A paginação dos relatórios nas Configurações acompanha esta liberação.",
  },
];

// Short summary of what a user may do, shown in the search suggestions:
// "só vê os anúncios", "nada liberado ainda" or a compact list.
export function permissionSummary(user: UserPermissions): string {
  const parts: string[] = [];
  if (user.create_ads) parts.push("cadastrar");
  if (user.publish_ads) parts.push("publicar");
  if (user.change_price) parts.push("preços");
  if (user.edit_identity) parts.push("identidade");
  if (user.edit_banner) parts.push("banner");
  if (user.edit_margin) parts.push("margem");
  if (user.edit_photo_limit) parts.push("fotos");
  if (user.edit_ai_threshold) parts.push("IA");
  if (user.validate_price) parts.push("validar preços");
  if (user.answer_questions) parts.push("responder perguntas");
  if (user.use_answer_suggestion) parts.push("sugestão IA");
  if (user.connect_mercado_livre) parts.push("conectar ML");
  if (user.use_barcode_lookup) parts.push("código de barras");
  if (user.use_catalog_dispute) parts.push("disputa de catálogo");
  if (user.use_ai_photo) parts.push("foto com IA");
  if (user.view_reports) parts.push("relatórios");
  if (parts.length === 0) return "só vê os anúncios (nada de edição liberado)";
  return `pode: ${parts.join(", ")}`;
}
