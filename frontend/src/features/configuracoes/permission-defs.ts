// O catálogo de liberações (flags) que o admin/super usuário pode dar
// a um usuário, com o resumo legível do que cada um pode fazer.
import { type UserPermissions } from "../../lib/app-helpers";

export const PERMISSION_DEFS: Array<{
  key:
    | "view_ads"
    | "create_ads"
    | "publish_ads"
    | "change_price"
    | "edit_identity"
    | "edit_banner"
    | "edit_margin"
    | "edit_photo_limit"
    | "edit_ai_threshold"
    | "validate_price";
  field:
    | "viewAds"
    | "createAds"
    | "publishAds"
    | "changePrice"
    | "editIdentity"
    | "editBanner"
    | "editMargin"
    | "editPhotoLimit"
    | "editAiThreshold"
    | "validatePrice";
  label: string;
  hint: string;
}> = [
  {
    key: "view_ads",
    field: "viewAds",
    label: "Ver os anúncios",
    hint: "Abre o painel, vê a lista, o funil e as descrições.",
  },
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
    hint: "Pode trocar o nome da loja, a frase, a cor e o logo do banner.",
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
    hint: "Vê o botão Análise de preços e confere se o preço está de acordo com a mediana do mercado. Enviar as correções continua pedindo a liberação “Mudar preços”.",
  },
];

// Short summary of what a user may do, shown in the search suggestions:
// "só vê os anúncios", "nada liberado ainda" or a compact list.
export function permissionSummary(user: UserPermissions): string {
  const parts: string[] = [];
  if (user.view_ads) parts.push("ver");
  if (user.create_ads) parts.push("cadastrar");
  if (user.publish_ads) parts.push("publicar");
  if (user.change_price) parts.push("preços");
  if (user.edit_identity) parts.push("identidade");
  if (user.edit_banner) parts.push("banner");
  if (user.edit_margin) parts.push("margem");
  if (user.edit_photo_limit) parts.push("fotos");
  if (user.edit_ai_threshold) parts.push("IA");
  if (user.validate_price) parts.push("validar preços");
  if (parts.length === 0) return "nada liberado ainda";
  if (parts.length === 1 && parts[0] === "ver") return "só vê os anúncios";
  return `pode: ${parts.join(", ")}`;
}
