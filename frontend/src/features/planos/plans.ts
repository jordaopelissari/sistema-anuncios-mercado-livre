// Os três planos do FarolML (Jordao, 2026-12-17) — fonte única da
// home, do cadastro público e dos bloqueios no painel. O plano é um
// conjunto de liberações: o usuário principal nasce com o conjunto do
// plano e só libera dentro dele (o servidor confere o teto).
// Básico: cadastrar anúncios e puxar/importar de forma simples.
// Médio: + disputa de catálogo/buy box e cadastro por código de
// barras/EAN. Completo: + tudo de IA (foto, sugestão de resposta).

export type PlanId = "basic" | "medium" | "complete";

export interface PlanDef {
  id: PlanId;
  name: string;
  price: string;
  popular: boolean;
  tagline: string;
  items: string[];
}

export const PLANS: PlanDef[] = [
  {
    id: "basic",
    name: "Básico",
    price: "R$ 49",
    popular: false,
    tagline: "Para começar a organizar a loja.",
    items: [
      "Cadastrar e publicar anúncios",
      "Puxar e importar os anúncios da sua conta",
      "Responder perguntas dos compradores",
      "Relatórios de vendas",
    ],
  },
  {
    id: "medium",
    name: "Médio",
    price: "R$ 99",
    popular: true,
    tagline: "Para disputar o destaque da página.",
    items: [
      "Tudo do Básico",
      "Disputa de catálogo e buy box acompanhada",
      "Preço para ganhar e fila de revisão",
      "Cadastro por código de barras e EAN",
    ],
  },
  {
    id: "complete",
    name: "Completo",
    price: "R$ 199",
    popular: false,
    tagline: "Com a IA trabalhando junto.",
    items: [
      "Tudo do Médio",
      "Cadastro por foto com identificação por IA",
      "Sugestão de resposta com IA (você aprova)",
      "Toda função nova de IA entra aqui",
    ],
  },
];

export function planName(plan: string): string {
  return PLANS.find((p) => p.id === plan)?.name ?? "Completo";
}

/** O próximo plano acima do atual (para o convite de subir). */
export function nextPlan(plan: string): PlanDef | null {
  const index = PLANS.findIndex((p) => p.id === plan);
  return index >= 0 && index < PLANS.length - 1
    ? (PLANS[index + 1] ?? null)
    : null;
}
