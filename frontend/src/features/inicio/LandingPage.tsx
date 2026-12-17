import { useState } from "react";
import { Barcode, FileCode2, ImagePlus, Lock, Menu, Search, ShieldCheck, TrendingUp, X } from "lucide-react";
import { Reveal, STAGES, type Stage } from "../../components/shared";
import { LOGO_SIZE_PX, type Banner } from "../../lib/app-helpers";
import logoFarolml from "../../assets-base64/logo-farolml";

export const STAGE_DESCRIPTIONS: Record<Stage, string> = {
  fotos: "A foto do produto é registrada e escolhida para o anúncio.",
  cadastro: "Título, preço, estoque, SKU e código de barras são preenchidos.",
  revisao: "Conferência final de aplicação, preço e descrição antes de publicar.",
  publicado: "Anúncio no ar no Mercado Livre, com o código dele guardado no painel.",
  pausado: "Anúncio temporariamente fora do ar, sem perder nada do cadastro.",
  finalizado: "Venda concluída ou anúncio encerrado — etapa final do funil.",
};

export function LandingPage(props: { banner: Banner; onAdminClick: () => void }) {
  const [menuOpen, setMenuOpen] = useState(false);
  // The landing is the product's public face, not any one seller's: the
  // store that uses the panel (União Auto Peças) is just one user of the
  // system, so its name and logo stay inside the admin area only.
  // Public palette: the landing always renders inside .public-theme
  // (the near-black identity shared with the Keycloak login and the
  // panel), never under the admin appearance setting.
  void props.banner;

  return (
    <>
      {/* Public header — scrolls with the page, like everywhere else.
          The admin entry stays discreet: inside the menu in the corner
          (and repeated, small, in the footer). */}
      <header className="bg-[var(--header-bg)] text-[var(--header-text)]">
        <div className="mx-auto w-full max-w-5xl px-4 pt-safe pb-8">
          <div className="relative mt-4 flex items-center gap-3">
            <img
              src={logoFarolml}
              alt="FarolML"
              width={44}
              height={44}
              className="h-11 w-11 shrink-0 rounded-[var(--radius)] object-cover"
            />
            <div className="min-w-0 flex-1">
              <p className="truncate text-base leading-tight font-extrabold tracking-tight uppercase">
                FarolML
              </p>
              <p className="truncate text-xs opacity-70">
                Preço certo, buy box sob controle
              </p>
            </div>
            <div className="relative shrink-0">
              <button
                type="button"
                onClick={() => setMenuOpen((open) => !open)}
                aria-expanded={menuOpen}
                aria-label={menuOpen ? "Fechar menu" : "Abrir menu"}
                className="flex items-center gap-2 rounded-full border border-white/25 px-3 py-2 text-sm font-bold"
              >
                {menuOpen ? (
                  <X size={18} aria-hidden />
                ) : (
                  <Menu size={18} aria-hidden />
                )}
                Menu
              </button>
              {menuOpen ? (
                <div className="absolute top-full right-0 z-20 mt-2 w-60 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-2 text-[var(--text)] shadow-lg">
                  <button
                    type="button"
                    onClick={props.onAdminClick}
                    className="menu-item flex w-full items-center gap-2.5 rounded-lg px-3 py-2.5 text-left text-sm font-bold"
                  >
                    <Lock size={16} aria-hidden />
                    <span>
                      Acessar o sistema
                      <span className="block text-xs font-medium text-[var(--dim)]">
                        Painel, cadastro e configurações — precisa entrar.
                      </span>
                    </span>
                  </button>
                </div>
              ) : null}
            </div>
          </div>

          {/* Hero — the FarolML pitch: price and buy box first. */}
          <div className="mt-8 flex flex-col gap-6 sm:flex-row sm:items-center">
            <div className="max-w-2xl flex-1">
            <p className="text-xs font-bold tracking-widest text-[var(--accent)] uppercase">
              FarolML · Mercado Livre
            </p>
            <h1 className="mt-2 text-3xl leading-tight font-extrabold tracking-tight sm:text-4xl">
              O farol dos seus preços no Mercado Livre.
            </h1>
            <p className="mt-3 text-base leading-relaxed opacity-80">
              O FarolML mostra onde você está perdendo a buy box, quanto
              falta para ganhar o destaque e quais anúncios parados estão
              caros — e ainda centraliza as perguntas dos compradores e
              acelera o cadastro, da foto até a publicação. Preço certo,
              anúncio sob controle, sem planilha.
            </p>
            <div className="mt-5 flex flex-wrap gap-2">
              <a
                href="#funil"
                className="rounded-[var(--radius)] bg-[var(--accent)] px-4 py-3 text-base font-bold text-[var(--accent-ink)]"
              >
                Ver como funciona
              </a>
              <button
                type="button"
                onClick={props.onAdminClick}
                className="flex items-center gap-2 rounded-[var(--radius)] border border-white/25 px-4 py-3 text-base font-bold"
              >
                <Lock size={18} aria-hidden />
                Acessar o sistema
              </button>
            </div>
            </div>
            <img
              src={logoFarolml}
              alt="FarolML — megafone preto em fundo amarelo"
              width={220}
              height={220}
              className="h-44 w-44 shrink-0 self-center rounded-[calc(var(--radius)*2)] object-cover shadow-2xl sm:h-56 sm:w-56"
            />
          </div>
        </div>
      </header>

      <main className="mx-auto w-full max-w-5xl px-4 pt-8 pb-10">
        {/* The funnel, explained stage by stage. */}
        <Reveal>
        <section id="funil" aria-label="Etapas do funil de anúncios">
          <h2 className="text-xl font-extrabold tracking-tight">
            Um funil simples, do clique à venda
          </h2>
          <p className="mt-1 max-w-2xl text-sm leading-relaxed text-[var(--dim)]">
            Todo anúncio anda pelas mesmas seis etapas. No painel do admin
            você move o anúncio de etapa com um toque e enxerga quantos estão
            parados em cada ponto do funil.
          </p>
          <ol className="mt-4 grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
            {STAGES.map((stage, i) => {
              const StageIcon = stage.icon;
              return (
                <li
                  key={stage.key}
                  className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4"
                >
                  <p className="flex items-center gap-2">
                    <span
                      className={`flex items-center gap-1 rounded-full px-2 py-0.5 text-xs font-bold ${stage.badgeClass}`}
                    >
                      <StageIcon size={13} aria-hidden />
                      {i + 1}. {stage.label}
                    </span>
                  </p>
                  <p className="mt-2 text-sm leading-relaxed text-[var(--dim)]">
                    {STAGE_DESCRIPTIONS[stage.key]}
                  </p>
                </li>
              );
            })}
          </ol>
        </section>
        </Reveal>

        {/* How creating an ad will work — the 6-step flow, step by step. */}
        <Reveal>
        <section className="mt-10" aria-label="Como vai funcionar a criação do anúncio">
          <h2 className="text-xl font-extrabold tracking-tight">
            Como vai funcionar: da foto ao anúncio publicado
          </h2>
          <p className="mt-1 max-w-2xl text-sm leading-relaxed text-[var(--dim)]">
            Criar um anúncio segue sempre a mesma sequência de seis etapas,
            pensada para o celular. É uma demonstração visual do fluxo — no
            admin, a página de cadastro já anda por essas etapas.
          </p>
          <ol className="mt-4 flex flex-col gap-3">
            {[
              {
                title: "Etapa 1 — Fotos",
                text: "“Tirar foto” abre direto a câmera traseira do celular; “Escolher da galeria” pega fotos já salvas (no computador, os dois abrem o seletor de arquivos). Dá para enviar várias de uma vez: até 6 entram na pesquisa por imagem e até 50 por anúncio. Cada foto aparece em pré-visualização na hora e a primeira vira a capa. Antes de salvar, dá para tirar uma foto da seleção; depois de salva, a foto não tem botão de excluir. O sistema conta sozinho e mostra o “Nº de fotos do Allef”.",
              },
              {
                title: "Etapa 2 — Identificação",
                text: "No botão “Puxar informações da foto”, a IA de visão lê as fotos em resolução maior (até 1600px) e identifica a peça, o veículo, os anos, o lado, a condição e os detalhes visíveis — cor, desgaste, se tem lâmpada. A tela mostra a confiança, os avisos e os textos lidos nas etiquetas. Abaixo de 0,65 de confiança, uma segunda opinião compara os veículos candidatos antes de preencher qualquer coisa. Tudo fica editável.",
              },
              {
                title: "Etapa 3 — Preço pesquisado de verdade",
                text: "Junto com a identificação, o sistema pesquisa anúncios da mesma peça, veículo, lado e condição no Mercado Livre Brasil e calcula preço sugerido, mínimo e máximo a partir dos comparáveis reais (título, preço e link), descartando valores fora da faixa. A referência é a mediana: o painel diz se o seu preço está de acordo com ela. Sem comparável da mesma peça — como o difusor central do Peugeot 207 — o preço fica em branco com aviso, sem inventar valor.",
              },
              {
                title: "Etapa 4 — Nº da peça",
                text: "O número da peça e o código OEM são pesquisados junto e o campo mostra se o número foi confirmado. Não confirmou, fica em branco com aviso. E dá para digitar ou corrigir conferindo na peça — como o farol do Uno, que foi de 52188590 para 51866513 depois da conferência.",
              },
              {
                title: "Etapa 5 — Revisão",
                text: "Antes de concluir, tudo aparece junto: fotos com a capa marcada, título, veículo e anos, lado, condição, número da peça, preço sugerido e final, e a descrição pronta terminando em “Vendedor Allef”. O checklist fixo confere: sempre Premium, opções em “Não”, “Vendedor Allef” no final, fotos mantidas e imagens de catálogo removidas. A tarifa Premium de 17% é calculada na tela.",
              },
              {
                title: "Etapa 6 — Publicado",
                text: "Confirmou, o anúncio entra na etapa Publicado com o número do anúncio (MLB) registrado e o status Ativo. A publicação no Mercado Livre em si continua manual, feita na conversa com a conta da loja — o sistema organiza o fluxo e guarda o registro, sem publicar sozinho pela API.",
              },
            ].map((step) => (
              <li
                key={step.title}
                className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4"
              >
                <h3 className="text-base font-bold">{step.title}</h3>
                <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
                  {step.text}
                </p>
              </li>
            ))}
          </ol>
        </section>
        </Reveal>

        {/* The short flow: cadastro by code (SKU / barcode). */}
        <Reveal>
        <section className="mt-10" aria-label="Cadastro por código de barras ou SKU">
          <h2 className="text-xl font-extrabold tracking-tight">
            E quando o cadastro é por código? O fluxo é mais curto
          </h2>
          <p className="mt-1 max-w-2xl text-sm leading-relaxed text-[var(--dim)]">
            Configurando o cadastro por SKU ou por código de barras nas
            configurações do admin, a página de cadastro muda o jeito de
            receber a peça — são cinco passos, sem análise da foto:
          </p>
          <ol className="mt-4 grid grid-cols-1 gap-3 sm:grid-cols-2">
            {[
              {
                title: "1. Consulta pelo código",
                text: "Você digita o SKU ou lê o código de barras e a consulta simples na base traz a peça: título, aplicação, nº da peça e OEM, preço de referência e estoque. Não achou? Dá para continuar e preencher à mão.",
              },
              {
                title: "2. Dados conferidos",
                text: "Os dados chegam preenchidos e editáveis — título, veículo, anos, lado, condição, preço e estoque. Nada de foto analisada: por código, a informação já é simples e direta.",
              },
              {
                title: "3. Fotos só para preencher",
                text: "As fotos entram no anúncio como estão, só para ilustrar a peça — a primeira vira a capa. A consulta já traz a foto cadastrada da peça, e dá para tirar ou escolher outras.",
              },
              {
                title: "4. Revisão e publicação",
                text: "A revisão monta a descrição e, com o uso avançado ligado, coloca o texto da peça no meio do HTML único da identidade visual, pronto para copiar. Confirmou, o anúncio entra em Publicado com o MLB registrado.",
              },
            ].map((step) => (
              <li
                key={step.title}
                className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4"
              >
                <h3 className="text-base font-bold">{step.title}</h3>
                <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
                  {step.text}
                </p>
              </li>
            ))}
          </ol>
        </section>
        </Reveal>

        {/* What the admin panel does. */}
        <Reveal>
        <section className="mt-10" aria-label="Recursos do painel">
          <h2 className="text-xl font-extrabold tracking-tight">
            O que o painel faz por você
          </h2>
          <div className="mt-4 grid grid-cols-1 gap-3 sm:grid-cols-2">
            <div className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
              <h3 className="flex items-center gap-2 text-base font-bold">
                <Barcode size={18} aria-hidden />
                Cadastro rápido, do seu jeito
              </h3>
              <p className="mt-1.5 text-sm leading-relaxed text-[var(--dim)]">
                O cadastro muda conforme o modo escolhido no admin. Por
                fotos, o fluxo completo analisa a foto para identificar a
                peça. Por SKU ou código de barras, as informações são mais
                simples e já estão na base: a consulta pelo código preenche
                os dados direto, sem analisar a foto — a foto entra só para
                preencher o anúncio.
              </p>
            </div>
            <div className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
              <h3 className="flex items-center gap-2 text-base font-bold">
                <FileCode2 size={18} aria-hidden />
                Identidade visual padrão em HTML
              </h3>
              <p className="mt-1.5 text-sm leading-relaxed text-[var(--dim)]">
                Um HTML só mantém todos os anúncios no mesmo padrão, sem
                partes separadas: cabeçalho da loja, a descrição da peça no
                meio e frete, envio, garantia, pagamento e devoluções
                escritos dentro do próprio código. Mexeu nele, já aparece
                nos anúncios. É um uso avançado, que pode ser ligado ou
                desligado nas configurações — desligado, ele some e o
                anúncio vai só com a descrição.
              </p>
            </div>
            <div className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
              <h3 className="flex items-center gap-2 text-base font-bold">
                <TrendingUp size={18} aria-hidden />
                Análise de preços pela mediana
              </h3>
              <p className="mt-1.5 text-sm leading-relaxed text-[var(--dim)]">
                A página de análise compara o preço de cada anúncio com a
                mediana de mercado e aponta quem está acima ou abaixo da
                faixa — a correção vai para o painel e para a publicação.
              </p>
            </div>
            <div className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
              <h3 className="flex items-center gap-2 text-base font-bold">
                <Search size={18} aria-hidden />
                Busca que acha a peça
              </h3>
              <p className="mt-1.5 text-sm leading-relaxed text-[var(--dim)]">
                Encontre qualquer anúncio por título, SKU, código de barras
                ou código do Mercado Livre, e filtre por etapa do funil.
              </p>
            </div>
            <div className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
              <h3 className="flex items-center gap-2 text-base font-bold">
                <ImagePlus size={18} aria-hidden />
                Banner da loja trocável
              </h3>
              <p className="mt-1.5 text-sm leading-relaxed text-[var(--dim)]">
                Nome, frase, cor e logo do banner são ajustáveis nas
                configurações do admin — o logo entra sempre no tamanho
                padrão de {LOGO_SIZE_PX} × {LOGO_SIZE_PX} px, sem distorcer
                o topo do painel.
              </p>
            </div>
            <div className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
              <h3 className="flex items-center gap-2 text-base font-bold">
                <ShieldCheck size={18} aria-hidden />
                Admin separado do público
              </h3>
              <p className="mt-1.5 text-sm leading-relaxed text-[var(--dim)]">
                Esta página inicial é pública e só apresenta o produto. O
                painel, o cadastro e as configurações ficam na área do
                admin, atrás de login — e dá para sair (logoff) a qualquer
                momento.
              </p>
            </div>
          </div>
        </section>
        </Reveal>

        {/* Three steps. */}
        <Reveal>
        <section className="mt-10" aria-label="Como funciona">
          <h2 className="text-xl font-extrabold tracking-tight">
            Como funciona no dia a dia
          </h2>
          <ol className="mt-4 flex flex-col gap-3">
            {[
              {
                title: "1. Fotografe e cadastre",
                text: "Chegou uma peça? Abra um anúncio novo, escolha a foto e preencha título, preço, estoque, SKU e código de barras.",
              },
              {
                title: "2. Revise e publique",
                text: "Confira aplicação e descrição na etapa de revisão e, quando estiver tudo certo, mova para Publicado com o código do Mercado Livre.",
              },
              {
                title: "3. Acompanhe pelo funil",
                text: "Pause quando faltar reposição, finalize quando vender — o painel mostra sempre quantos anúncios estão em cada etapa.",
              },
            ].map((step) => (
              <li
                key={step.title}
                className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4"
              >
                <h3 className="text-base font-bold">{step.title}</h3>
                <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
                  {step.text}
                </p>
              </li>
            ))}
          </ol>
        </section>
        </Reveal>
      </main>

      <footer className="border-t border-[var(--border)]">
        <div className="mx-auto flex w-full max-w-5xl flex-wrap items-center gap-3 px-4 py-5">
          <p className="min-w-0 flex-1 text-sm text-[var(--dim)]">
            Painel de anúncios do Mercado Livre — MVP em evolução.
          </p>
          <button
            type="button"
            onClick={props.onAdminClick}
            aria-label="Acessar o sistema"
            className="flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm font-bold"
          >
            <Lock size={14} aria-hidden />
            Acessar o sistema
          </button>
        </div>
      </footer>
    </>
  );
}
