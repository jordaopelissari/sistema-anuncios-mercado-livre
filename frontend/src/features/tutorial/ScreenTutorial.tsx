import { useEffect, useRef, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Check, GraduationCap, X } from "lucide-react";
import { api } from "../../api/client";
import { BodyPortal } from "../../components/shared";

// Tutorial de cada tela (pedido do Jordao, 2026-12-17): toda tela do
// painel explica como funciona, no mesmo molde do popup da disputa
// de catálogo — abre ao entrar na tela, com "não mostrar de novo"
// POR USUÁRIO, persistido no backend pela mesma preferência por
// usuário que já existia (api.getPreference/setPreference). Não há
// sistema paralelo: cada tutorial é só uma chave dessa preferência,
// e as Configurações reabilitam todas de uma vez (valor "0").
//
// Textos curtos, em português, um por tela/fluxo principal. Quem
// marca "não mostrar de novo" não vê mais AQUELE tutorial; os outros
// continuam aparecendo nas telas deles até serem dispensados também.

export type TutorialId =
  | "painel"
  | "novo-anuncio"
  | "cadastro-fotos"
  | "cadastro-rapido"
  | "cadastro-catalogo"
  | "precos-catalogo"
  | "precos-revisao"
  | "perguntas"
  | "relatorios"
  | "republicar"
  | "configuracoes"
  | "usuarios"
  | "conexao-ml";

// A chave do popup da disputa de catálogo, que já existia antes dos
// tutoriais por tela — entra na lista para o "reabilitar todas" das
// Configurações valer para ele também.
export const CATALOG_DISPUTE_POPUP_KEY = "catalog_dispute_popup_dismissed";

export function tutorialPreferenceKey(id: TutorialId): string {
  return `tutorial_${id.replace(/-/g, "_")}_dismissed`;
}

export const ALL_TUTORIAL_PREFERENCE_KEYS: string[] = [
  ...(
    [
      "painel",
      "novo-anuncio",
      "cadastro-fotos",
      "cadastro-rapido",
      "cadastro-catalogo",
      "precos-catalogo",
      "precos-revisao",
      "perguntas",
      "relatorios",
      "republicar",
      "configuracoes",
      "usuarios",
      "conexao-ml",
    ] as TutorialId[]
  ).map(tutorialPreferenceKey),
  CATALOG_DISPUTE_POPUP_KEY,
];

interface TutorialContent {
  title: string;
  intro: string;
  points: string[];
}

const TUTORIALS: Record<TutorialId, TutorialContent> = {
  painel: {
    title: "Painel e anúncios da loja",
    intro:
      "Aqui ficam todos os anúncios da sua loja, do cadastro até a venda.",
    points: [
      "O funil no topo conta quantos anúncios estão em cada etapa: fotos, cadastro, revisão, publicado, pausado e finalizado.",
      "Busque por título, SKU, código de barras ou código do Mercado Livre, e filtre por etapa para achar um anúncio rápido.",
      "Em cada cartão você avança a etapa, edita o anúncio e vê a descrição. Os botões do topo levam às outras áreas que o seu usuário pode usar.",
    ],
  },
  "novo-anuncio": {
    title: "Novo anúncio: escolha como a peça entra",
    intro: "Cada peça entra do jeito mais rápido para ela.",
    points: [
      "Fotos: você fotografa a peça e o sistema ajuda a identificar e preencher o cadastro.",
      "Código de barras ou SKU: digite ou leia o código e o sistema busca os dados da peça.",
      "Buscar no catálogo: produto novo que já tem página no Mercado Livre publica ligado à ficha e disputa o destaque da página.",
      "O modo marcado como padrão vem das Configurações, mas a escolha aqui vale só para este anúncio.",
    ],
  },
  "cadastro-fotos": {
    title: "Cadastro por fotos, em etapas",
    intro: "Da foto ao publicado, uma etapa de cada vez — sem pular nada.",
    points: [
      "Envie as fotos da peça e confira a identificação sugerida: título, veículo, lado e número da peça.",
      "Defina preço e estoque (os dois são obrigatórios para publicar) e revise a descrição gerada — você pode editar tudo antes de salvar.",
      "Peça nova pode ser ligada a uma ficha do catálogo para disputar o destaque; usada publica avulsa, pelo próprio anúncio.",
    ],
  },
  "cadastro-rapido": {
    title: "Cadastro rápido por código",
    intro: "Com o código da peça, o cadastro já vem quase pronto.",
    points: [
      "Digite o SKU ou o código de barras e confira os dados encontrados: título, veículo e especificações.",
      "A foto entra para mostrar a peça no anúncio; preço e estoque você define aqui, e os dois são obrigatórios para publicar.",
      "Revise a descrição antes de salvar — nada publica sem você conferir.",
    ],
  },
  "cadastro-catalogo": {
    title: "Publicar ligado à ficha do catálogo",
    intro:
      "Produto novo que já tem página no Mercado Livre não precisa de anúncio avulso.",
    points: [
      "Busque a ficha pelo nome da peça (pelo menos uma palavra com 3 ou mais letras) e confira lado, ano e versão antes de ligar.",
      "Título, fotos e especificações vêm da ficha; você define preço, estoque e frete.",
      "Seu anúncio entra na disputa do destaque da página — a Análise de preços acompanha se você está ganhando.",
    ],
  },
  "precos-catalogo": {
    title: "Análise de preços: disputa de catálogo",
    intro:
      "Esta fila é dos produtos novos ligados a uma ficha do catálogo.",
    points: [
      "Cada item mostra se você está ganhando o destaque da página, dividindo o primeiro lugar ou perdendo a disputa — e o motivo, por escrito.",
      "Quando há um preço pra ganhar, ele já vem preenchido: confira, ajuste se quiser e aplique. Nada muda sem a sua aprovação.",
      "Não é só preço: frete, envio, reputação e parcelamento também contam na disputa.",
    ],
  },
  "precos-revisao": {
    title: "Análise de preços: revisão do próprio anúncio",
    intro:
      "Esta fila é dos anúncios usados ou avulsos, que não disputam catálogo.",
    points: [
      "O diagnóstico vem do comportamento do próprio anúncio: dias publicado, visitas, perguntas e vendas.",
      "Anúncio parado há muito tempo, com visita e sem venda, costuma indicar preço alto — o motivo vem escrito em cada item.",
      "O preço sugerido é só um ponto de partida: você confere, ajusta e aprova antes de qualquer mudança.",
    ],
  },
  perguntas: {
    title: "Perguntas de compradores",
    intro: "Responder rápido ajuda a reputação da loja e a venda.",
    points: [
      "As perguntas pendentes ficam em destaque; respondidas e o histórico de cada comprador ficam nas outras abas.",
      "A sugestão de resposta é um rascunho: leia, edite e aprove o texto exato — ela nunca é enviada sozinha.",
      "Negociação, garantia e estado de peça usada são decisão sua: nesses casos, responda com as suas palavras.",
    ],
  },
  relatorios: {
    title: "Relatórios da loja",
    intro: "Os números dos seus anúncios, por situação.",
    points: [
      "Escolha o relatório — abertos, publicados, pausados, finalizados ou vendas — e ordene a lista do jeito que preferir.",
      "Os totais somam o relatório inteiro, não só a página na tela; a taxa de venda entra na conta do ganho estimado.",
      "Exportar em PDF ou Excel leva o relatório completo, sempre — nunca só a página que você está vendo.",
    ],
  },
  republicar: {
    title: "Republicar com a nova identidade",
    intro:
      "Quando a identidade visual dos anúncios muda, os já publicados ficam com a versão antiga.",
    points: [
      "Esta fila lista os anúncios publicados com a identidade anterior, para atualizar a descrição deles no Mercado Livre.",
      "Confira a prévia de cada um e republice a página inteira de uma vez — o andamento aparece item a item.",
      "Salvar a identidade nas Configurações não altera o que já está publicado: é esta fila que atualiza.",
    ],
  },
  configuracoes: {
    title: "Configurações da sua conta",
    intro: "Toque numa função para abrir — uma de cada vez.",
    points: [
      "Aqui ficam o banner da loja, a conexão com o Mercado Livre, o cadastro padrão, as paginações, os limites e a identidade dos anúncios.",
      "O que estiver com cadeado precisa de liberação: quem libera é o super usuário de controle da conta.",
      "Nesta tela você também reabilita as mensagens de tutorial, se quiser ver as explicações de novo.",
    ],
  },
  usuarios: {
    title: "Usuários e liberações",
    intro: "Quem pode fazer o quê nesta conta.",
    points: [
      "A liberação é por usuário: um pode só olhar os anúncios, outro pode cadastrar, publicar e responder perguntas.",
      "Busque pelo nome e toque no usuário para ver e mudar o que está liberado para ele.",
      "Quem faz as liberações é o super usuário de controle da conta — e liberar uma função para alguém só vale enquanto ele também tiver essa função.",
    ],
  },
  "conexao-ml": {
    title: "Conexão com o Mercado Livre",
    intro: "É esta conexão que traz os anúncios da loja para o painel.",
    points: [
      "A autorização é feita na página do próprio Mercado Livre: a senha da conta nunca passa pelo FarolML.",
      "Conectado, o sistema importa os anúncios existentes e sincroniza preços, perguntas e a disputa de catálogo.",
      "Conectar, desconectar e importar é função do super usuário da loja com essa liberação; os demais usuários veem o status da conexão.",
    ],
  },
};

// O popup em si, no molde do da disputa de catálogo (mesmo visual,
// mesmo "não mostrar de novo"), caprichado para o celular: vira uma
// folha que sobe de baixo, cabe em 360px, rola por dentro quando o
// texto é maior que a tela e mantém o botão sempre alcançável.
export function ScreenTutorial(props: {
  storeId: string;
  tutorial: TutorialId;
}) {
  const queryClient = useQueryClient();
  const key = tutorialPreferenceKey(props.tutorial);
  const [closed, setClosed] = useState(false);
  const [dontShowAgain, setDontShowAgain] = useState(false);
  const confirmRef = useRef<HTMLButtonElement | null>(null);

  const preferenceQuery = useQuery({
    queryKey: ["preference", props.storeId, key],
    queryFn: () => api.getPreference({ storeId: props.storeId, key }),
  });

  const dismissMutation = useMutation({
    mutationFn: async () =>
      await api.setPreference({ storeId: props.storeId, key, value: "1" }),
    onSuccess: () =>
      queryClient.invalidateQueries({
        queryKey: ["preference", props.storeId, key],
      }),
  });

  // Trocar de tutorial no mesmo lugar (ex.: as duas filas da
  // Análise de preços) recomeça: fechar um não fecha o outro.
  useEffect(() => {
    setClosed(false);
    setDontShowAgain(false);
  }, [props.tutorial]);

  const open =
    !closed &&
    preferenceQuery.isSuccess &&
    preferenceQuery.data?.value !== "1";

  useEffect(() => {
    if (open) confirmRef.current?.focus();
  }, [open]);

  if (!open) return null;

  const content = TUTORIALS[props.tutorial];

  function close() {
    if (dontShowAgain) dismissMutation.mutate();
    setClosed(true);
  }

  return (
    <BodyPortal>
      <div
        className="fixed inset-0 z-50 flex items-end justify-center bg-black/55 p-0 sm:items-center sm:p-4"
        role="dialog"
        aria-modal="true"
        aria-labelledby={`tutorial-${props.tutorial}-title`}
        onClick={(e) => {
          if (e.target === e.currentTarget) close();
        }}
        onKeyDown={(e) => {
          if (e.key === "Escape") close();
        }}
      >
        <div className="tutorial-enter flex max-h-[92dvh] w-full max-w-md flex-col overflow-hidden rounded-t-3xl border border-[var(--border)] bg-[var(--surface)] text-[var(--text)] shadow-2xl sm:rounded-[var(--radius)]">
          <div className="flex items-start gap-3 px-5 pt-5">
            <span className="flex h-11 w-11 shrink-0 items-center justify-center rounded-2xl bg-[var(--accent)] text-[var(--accent-ink)]">
              <GraduationCap size={22} aria-hidden />
            </span>
            <div className="min-w-0 flex-1">
              <p className="text-[11px] font-extrabold tracking-[0.14em] text-[var(--accent-strong)] uppercase">
                Como funciona
              </p>
              <h2
                id={`tutorial-${props.tutorial}-title`}
                className="mt-0.5 text-lg leading-snug font-extrabold text-balance"
              >
                {content.title}
              </h2>
            </div>
            <button
              type="button"
              onClick={close}
              aria-label="Fechar explicação"
              className="btn-icon -mt-1 -mr-1 flex h-11 w-11 shrink-0 items-center justify-center rounded-full border border-[var(--border)]"
            >
              <X size={17} aria-hidden />
            </button>
          </div>

          <div className="min-h-0 flex-1 overflow-y-auto overscroll-contain px-5 pt-3 pb-2">
            <p className="text-sm leading-relaxed text-[var(--dim)]">
              {content.intro}
            </p>
            <ul className="mt-3 flex flex-col gap-2.5">
              {content.points.map((point) => (
                <li key={point} className="flex items-start gap-2.5">
                  <span className="mt-0.5 flex h-5 w-5 shrink-0 items-center justify-center rounded-full bg-[var(--accent-soft)] text-[var(--accent-strong)]">
                    <Check size={12} strokeWidth={3} aria-hidden />
                  </span>
                  <span className="min-w-0 text-sm leading-relaxed">
                    {point}
                  </span>
                </li>
              ))}
            </ul>
          </div>

          <div className="shrink-0 border-t border-[var(--border)] px-5 pt-3 pb-[max(1.25rem,env(safe-area-inset-bottom))] sm:pb-5">
            <label className="flex min-h-11 cursor-pointer items-center gap-2.5 text-sm font-bold">
              <input
                type="checkbox"
                checked={dontShowAgain}
                onChange={(e) => setDontShowAgain(e.target.checked)}
                className="h-5 w-5 shrink-0 accent-[var(--accent)]"
              />
              Não mostrar de novo para mim
            </label>
            <button
              ref={confirmRef}
              type="button"
              onClick={close}
              className="mt-2 min-h-12 w-full rounded-[var(--radius)] bg-[var(--accent)] px-4 py-3 text-base font-extrabold text-[var(--accent-ink)]"
            >
              Entendi
            </button>
          </div>
        </div>
      </div>
    </BodyPortal>
  );
}
