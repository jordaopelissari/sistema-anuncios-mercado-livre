import type { CSSProperties } from "react";
import {
  Barcode,
  CheckCircle2,
  Lock,
  MessageCircleQuestion,
  Search,
  Sparkles,
  TrendingUp,
  Trophy,
} from "lucide-react";
import { Reveal, type Stage } from "../../components/shared";
import { type Appearance, type Banner } from "../../lib/app-helpers";
import { ThemeToggle } from "../../components/ThemeToggle";
import { FarolAnimated } from "../../components/FarolAnimated";
import { PLANS, type PlanId } from "../plans/plans";

export const STAGE_DESCRIPTIONS: Record<Stage, string> = {
  fotos: "A foto do produto é registrada e escolhida para o anúncio.",
  cadastro: "Título, preço, estoque, SKU e código de barras são preenchidos.",
  revisao: "Conferência final de aplicação, preço e descrição antes de publicar.",
  publicado: "Anúncio no ar no Mercado Livre, com o código dele guardado no painel.",
  pausado: "Anúncio temporariamente fora do ar, sem perder nada do cadastro.",
  finalizado: "Venda concluída ou anúncio encerrado — etapa final do funil.",
};

const SALES_POINTS = [18, 22, 21, 27, 31, 30, 38, 44, 43, 52, 58, 67];

function SalesChart() {
  const width = 320;
  const height = 132;
  const padX = 8;
  const padTop = 18;
  const padBottom = 22;
  const max = Math.max(...SALES_POINTS);
  const stepX = (width - padX * 2) / (SALES_POINTS.length - 1);
  const coords = SALES_POINTS.map(
    (value, i) =>
      [
        padX + i * stepX,
        padTop + (1 - value / max) * (height - padTop - padBottom),
      ] as const,
  );

  const linePath = coords
    .map(([x, y], i) => {
      if (i === 0) return `M ${x} ${y}`;
      const [px, py] = coords[i - 1] ?? [x, y];
      const [nx, ny] = coords[i + 1] ?? [x, y];
      const [ppx, ppy] = coords[i - 2] ?? [px, py];
      const c1x = px + (x - ppx) / 6;
      const c1y = py + (y - ppy) / 6;
      const c2x = x - (nx - px) / 6;
      const c2y = y - (ny - py) / 6;
      return `C ${c1x} ${c1y}, ${c2x} ${c2y}, ${x} ${y}`;
    })
    .join(" ");
  const baseline = height - padBottom;
  const areaPath = `${linePath} L ${width - padX} ${baseline} L ${padX} ${baseline} Z`;
  const last = coords[coords.length - 1] ?? [width - padX, padTop];
  const first = coords[0] ?? [padX, baseline];
  return (
    <svg
      viewBox={`0 0 ${width} ${height}`}
      className="sales-chart h-32 w-full"
      role="img"
      aria-label="Gráfico ilustrativo animado: vendas semanais subindo de 18 para 67 em 12 semanas após as correções de preço"
    >
      <defs>
        <linearGradient id="sales-area" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stopColor="var(--accent)" stopOpacity="0.45" />
          <stop offset="100%" stopColor="var(--accent)" stopOpacity="0.02" />
        </linearGradient>
      </defs>
      <g className="chart-grid" stroke="var(--border)" strokeWidth="1">
        {[0.25, 0.5, 0.75, 1].map((f) => {
          const y = padTop + (1 - f) * (height - padTop - padBottom);
          return (
            <line
              key={f}
              x1={padX}
              x2={width - padX}
              y1={y}
              y2={y}
              strokeDasharray="3 5"
              opacity="0.7"
            />
          );
        })}
        <line x1={padX} x2={width - padX} y1={baseline} y2={baseline} />
      </g>
      <path className="chart-area" d={areaPath} fill="url(#sales-area)" />
      <path
        className="chart-line"
        d={linePath}
        pathLength={100}
        fill="none"
        stroke="var(--accent-strong)"
        strokeWidth="3"
        strokeLinejoin="round"
        strokeLinecap="round"
      />
      <path
        className="chart-sweep"
        d={linePath}
        pathLength={100}
        fill="none"
        stroke="#ffffff"
        strokeWidth="3.5"
        strokeLinejoin="round"
        strokeLinecap="round"
        opacity="0"
      />
      {coords.map(([x, y], i) => (
        <circle
          key={i}
          className="chart-point"
          style={{ "--point-delay": `${0.25 + i * 0.11}s` } as CSSProperties}
          cx={x}
          cy={y}
          r={i === coords.length - 1 ? 4.5 : 2.6}
          fill="var(--surface)"
          stroke="var(--accent-strong)"
          strokeWidth="2"
        />
      ))}
      <circle
        className="chart-pulse"
        cx={last[0]}
        cy={last[1]}
        r="5"
        fill="none"
        stroke="var(--accent-strong)"
        strokeWidth="2"
      />
      <text
        className="chart-label"
        style={{ "--label-delay": "0.5s" } as CSSProperties}
        x={first[0]}
        y={first[1] - 8}
        fontSize="11"
        fontWeight="700"
        fill="var(--dim)"
      >
        18
      </text>
      <text
        className="chart-label"
        style={{ "--label-delay": "1.7s" } as CSSProperties}
        x={last[0]}
        y={last[1] - 10}
        textAnchor="end"
        fontSize="12"
        fontWeight="800"
        fill="var(--accent-strong)"
      >
        67
      </text>
      <text x={padX} y={height - 6} fontSize="10" fill="var(--dim)">
        Semana 1
      </text>
      <text
        x={width - padX}
        y={height - 6}
        textAnchor="end"
        fontSize="10"
        fill="var(--dim)"
      >
        Semana 12
      </text>
    </svg>
  );
}

function BeforeAfterBars() {
  const rows = [
    { label: "Antes", value: 23, className: "bg-[var(--border)]", delay: "0.1s" },
    {
      label: "Com o FarolML",
      value: 71,
      className:
        "bg-gradient-to-r from-[var(--accent)] to-[var(--accent-strong)]",
      delay: "0.35s",
    },
  ];
  return (
    <div
      className="flex flex-col gap-3"
      role="img"
      aria-label="Gráfico ilustrativo: anúncios ganhando a buy box sobem de 23% para 71% com o FarolML"
    >
      {rows.map((row) => (
        <div key={row.label}>
          <div className="flex items-baseline justify-between text-sm">
            <span className="font-semibold">{row.label}</span>
            <span className="font-extrabold">{row.value}%</span>
          </div>
          <div className="mt-1 h-3 overflow-hidden rounded-full bg-[var(--bg)]">
            <div
              className={`chart-bar-fill h-full rounded-full ${row.className}`}
              style={
                {
                  width: `${row.value}%`,
                  "--bar-delay": row.delay,
                } as CSSProperties
              }
            />
          </div>
        </div>
      ))}
    </div>
  );
}

export function LandingPage(props: {
  banner: Banner;
  appearance: Appearance;
  onToggleAppearance: () => void;
  onAdminClick: () => void;
  onSubscribe: (plan: PlanId) => void;
  firstName: string | null;
  onOpenPanel: () => void;
}) {
  const loggedIn = props.firstName !== null;
  const displayName =
    props.firstName && props.firstName.length > 20
      ? `${props.firstName.slice(0, 20).trimEnd()}…`
      : props.firstName;

  void props.banner;

  return (
    <>
      <header className="sticky top-0 z-30 border-b border-[var(--border)] bg-[var(--header-bg)]/95 text-[var(--header-text)] backdrop-blur">
        <div className="mx-auto flex h-16 w-full max-w-6xl items-center gap-2 px-3 pt-safe sm:h-[72px] sm:gap-4 sm:px-6">
          <a href="#" className="flex shrink-0 items-center gap-2 sm:gap-3" aria-label="FarolML — página inicial">
            <FarolAnimated
              size={44}
              decorative
              className="h-10 w-10 shrink-0 rounded-[var(--radius)] sm:h-11 sm:w-11"
            />
            <span className="max-[359px]:hidden">
              <span className="block text-base leading-tight font-extrabold tracking-tight whitespace-nowrap sm:text-lg">
                FarolML
              </span>
              <span className="hidden text-xs leading-tight whitespace-nowrap text-[var(--dim)] sm:block">
                Preço certo, buy box sob controle
              </span>
            </span>
          </a>
          <nav className="ml-auto flex shrink-0 items-center gap-1 sm:gap-3" aria-label="Ações">
            <ThemeToggle
              appearance={props.appearance}
              onToggle={props.onToggleAppearance}
            />
            {loggedIn ? (
              <>
                <span
                  title={displayName ?? undefined}
                  className="max-w-24 min-w-0 truncate text-sm font-bold whitespace-nowrap sm:max-w-28 md:max-w-44 lg:max-w-64"
                >
                  Olá, {displayName}
                </span>
                <button
                  type="button"
                  onClick={props.onOpenPanel}
                  className="flex min-h-11 items-center rounded-[var(--radius)] bg-[var(--accent)] px-3 text-sm font-extrabold whitespace-nowrap text-[var(--accent-ink)] sm:px-5"
                >
                  <span className="hidden sm:inline">Acessar o painel</span>
                  <span className="sm:hidden">Painel</span>
                </button>
              </>
            ) : (
              <>
                <button
                  type="button"
                  onClick={() => props.onSubscribe("medium")}
                  className="flex min-h-11 items-center rounded-[var(--radius)] bg-[var(--accent)] px-3 text-sm font-extrabold whitespace-nowrap text-[var(--accent-ink)] sm:px-5"
                >
                  Assinar
                </button>
                <button
                  type="button"
                  onClick={props.onAdminClick}
                  className="flex min-h-11 items-center gap-2 rounded-[var(--radius)] border border-[var(--header-border)] bg-[var(--surface)] px-3 text-sm font-bold whitespace-nowrap sm:px-5"
                >
                  <Lock size={16} aria-hidden className="hidden sm:block" />
                  <span className="hidden sm:inline">Acessar o sistema</span>
                  <span className="sm:hidden">Acessar</span>
                </button>
              </>
            )}
          </nav>
        </div>
      </header>

      <main className="mx-auto w-full max-w-6xl px-4 sm:px-6">
        <section className="grid items-center gap-10 py-12 lg:grid-cols-2 lg:py-16">
          <div>
            <FarolAnimated size={88} className="mb-6 block h-[88px] w-[88px] shrink-0 rounded-[calc(var(--radius)*1.25)] shadow-[0_16px_40px_rgb(255_204_0/0.28)] ring-1 ring-black/10" />
            <p className="inline-flex items-center gap-1.5 rounded-full bg-[var(--accent-soft)] px-3 py-1 text-xs font-extrabold tracking-wide uppercase">
              <Sparkles size={13} aria-hidden />
              Para vendedores do Mercado Livre
            </p>
            <h1 className="mt-4 text-4xl leading-[1.08] font-extrabold tracking-tight sm:text-5xl">
              O farol dos seus preços no Mercado Livre.
            </h1>
            <p className="mt-4 max-w-xl text-lg leading-relaxed text-[var(--dim)]">
              Veja onde você está perdendo a buy box, quanto falta para
              ganhar o destaque e quais anúncios parados estão caros — com
              as perguntas dos compradores respondidas e o cadastro rápido,
              da foto à publicação. Sem planilha.
            </p>
            <div className="mt-7 flex flex-col gap-3 sm:flex-row sm:flex-wrap">
              {loggedIn ? (
                <button
                  type="button"
                  onClick={props.onOpenPanel}
                  className="flex min-h-12 items-center justify-center rounded-[var(--radius)] bg-[var(--accent)] px-6 py-3.5 text-base font-extrabold text-[var(--accent-ink)] shadow-sm"
                >
                  Acessar o painel
                </button>
              ) : (
                <>
                  <button
                    type="button"
                    onClick={() => props.onSubscribe("medium")}
                    className="flex min-h-12 items-center justify-center rounded-[var(--radius)] bg-[var(--accent)] px-6 py-3.5 text-base font-extrabold text-[var(--accent-ink)] shadow-sm"
                  >
                    Assinar agora
                  </button>
                  <button
                    type="button"
                    onClick={props.onAdminClick}
                    className="flex min-h-12 items-center justify-center gap-2 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-6 py-3.5 text-base font-bold"
                  >
                    <Lock size={18} aria-hidden />
                    Acessar o sistema
                  </button>
                </>
              )}
            </div>
            <ul className="mt-7 flex flex-wrap gap-x-5 gap-y-2 text-sm font-semibold text-[var(--dim)]">
              {["Disputa de buy box", "Perguntas com IA aprovada por você", "Cadastro por foto, SKU ou catálogo"].map(
                (item) => (
                  <li key={item} className="flex items-center gap-1.5">
                    <CheckCircle2 size={16} aria-hidden className="text-[var(--success)]" />
                    {item}
                  </li>
                ),
              )}
            </ul>
          </div>

          <div className="rounded-[calc(var(--radius)*1.5)] border border-[var(--border)] bg-[var(--surface)] p-5 shadow-[0_24px_64px_rgb(0_0_0/0.45)]">
            <div className="flex items-start justify-between gap-3">
              <div>
                <p className="text-sm font-bold">Vendas da loja</p>
                <p className="text-xs text-[var(--dim)]">Últimas 12 semanas · dados ilustrativos</p>
              </div>
              <span className="flex items-center gap-1 rounded-full bg-[var(--success-soft)] px-2.5 py-1 text-xs font-extrabold text-[var(--success)]">
                <TrendingUp size={13} aria-hidden />
                +272%
              </span>
            </div>
            <div className="mt-3">
              <SalesChart />
            </div>
            <div className="mt-4 grid grid-cols-3 gap-3 border-t border-[var(--border)] pt-4 text-center">
              {[
                { value: "71%", label: "da buy box" },
                { value: "12 sem.", label: "de acompanhamento" },
                { value: "24h", label: "de olho no preço" },
              ].map((stat) => (
                <div key={stat.label}>
                  <p className="text-lg leading-none font-extrabold">
                    {stat.value}
                  </p>
                  <p className="mt-1 text-xs text-[var(--dim)]">{stat.label}</p>
                </div>
              ))}
            </div>
          </div>
        </section>

        <Reveal>
          <section className="pb-14" aria-label="O que o FarolML faz">
            <h2 className="text-2xl font-extrabold tracking-tight">
              Preço certo, sem ficar vigiando a página
            </h2>
            <p className="mt-2 max-w-2xl text-sm leading-relaxed text-[var(--dim)]">
              O FarolML acompanha seus anúncios no Mercado Livre e mostra
              onde o preço está segurando a venda — e o que fazer.
            </p>
            <div className="mt-6 grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
              {[
                {
                  icon: Trophy,
                  title: "Disputa de buy box",
                  text: "Produto de catálogo: veja se você está ganhando o destaque, dividindo ou perdendo — e o preço para ganhar.",
                },
                {
                  icon: TrendingUp,
                  title: "Anúncio parado tem motivo",
                  text: "Usado ou avulso sem vender: dias no ar, visitas e perguntas viram um diagnóstico escrito, sem achismo.",
                },
                {
                  icon: MessageCircleQuestion,
                  title: "Perguntas respondidas",
                  text: "Central de perguntas com sugestão de resposta — você lê, edita e aprova. Nada envia sozinho.",
                },
                {
                  icon: Barcode,
                  title: "Cadastro do seu jeito",
                  text: "Por foto com IA, código de barras, EAN, SKU ou direto na ficha do catálogo, disputando a buy box.",
                },
              ].map((feature) => (
                <article
                  key={feature.title}
                  className="rounded-[calc(var(--radius)*1.5)] border border-[var(--border)] bg-[var(--surface)] p-5"
                >
                  <span className="flex w-fit items-center justify-center rounded-full bg-[var(--accent-soft)] p-2.5">
                    <feature.icon size={20} aria-hidden />
                  </span>
                  <h3 className="mt-3 text-base font-extrabold">
                    {feature.title}
                  </h3>
                  <p className="mt-1.5 text-sm leading-relaxed text-[var(--dim)]">
                    {feature.text}
                  </p>
                </article>
              ))}
            </div>
          </section>
        </Reveal>

        <Reveal>
          <section className="pb-14" aria-label="Como funciona">
            <h2 className="text-2xl font-extrabold tracking-tight">
              Como funciona
            </h2>
            <ol className="mt-6 grid gap-4 sm:grid-cols-3">
              {[
                {
                  title: "1. Conecte a sua loja",
                  text: "Você autoriza a conta do Mercado Livre uma vez; seus anúncios são importados e acompanhados.",
                },
                {
                  title: "2. Veja onde perde",
                  text: "Disputa de catálogo e revisão de preço mostram, anúncio a anúncio, onde o preço trava a venda.",
                },
                {
                  title: "3. Corrija e acompanhe",
                  text: "Ajuste o preço com o número na mão e veja a buy box e as vendas responderem semana a semana.",
                },
              ].map((step) => (
                <li
                  key={step.title}
                  className="rounded-[calc(var(--radius)*1.5)] border border-[var(--border)] bg-[var(--surface)] p-5"
                >
                  <h3 className="text-base font-extrabold">{step.title}</h3>
                  <p className="mt-2 text-sm leading-relaxed text-[var(--dim)]">
                    {step.text}
                  </p>
                </li>
              ))}
            </ol>
            <p className="mt-5 flex items-center gap-2 text-sm font-semibold text-[var(--dim)]">
              <Search size={16} aria-hidden />
              E ache qualquer anúncio por título, SKU, código de barras ou código do Mercado Livre.
            </p>
          </section>
        </Reveal>

        <Reveal>
          <section className="pb-14" aria-label="Planos do FarolML">
            <h2 className="text-2xl font-extrabold tracking-tight">Planos para cada tamanho de loja</h2>
            <p className="mt-2 max-w-2xl text-sm leading-relaxed text-[var(--dim)]">
              Comece no Básico e suba de plano quando a loja crescer — a disputa de buy box entra no Médio, a IA no Completo. Sem fidelidade.
            </p>
            <div className="mt-6 grid items-stretch gap-4 md:grid-cols-3">
              {PLANS.map((plan) => (
                <article
                  key={plan.name}
                  className={`flex flex-col rounded-[calc(var(--radius)*1.5)] border bg-[var(--surface)] p-6 ${
                    plan.popular
                      ? "border-[var(--accent-strong)] shadow-[0_12px_32px_rgb(30_41_59/0.10)]"
                      : "border-[var(--border)]"
                  }`}
                >
                  {plan.popular ? (
                    <p className="mb-3 inline-flex w-fit rounded-full bg-[var(--accent)] px-3 py-1 text-xs font-extrabold text-[var(--accent-ink)]">
                      Mais escolhido
                    </p>
                  ) : null}
                  <h3 className="text-base font-extrabold">{plan.name}</h3>
                  <p className="mt-2 text-3xl font-extrabold tracking-tight">
                    {plan.price}
                    <span className="text-sm font-semibold text-[var(--dim)]"> /mês</span>
                  </p>
                  <ul className="mt-4 flex-1 space-y-2 text-sm leading-relaxed text-[var(--dim)]">
                    {plan.items.map((item) => (
                      <li key={item} className="flex items-start gap-2">
                        <span aria-hidden className="mt-1.5 h-1.5 w-1.5 shrink-0 rounded-full bg-[var(--accent)]" />
                        {item}
                      </li>
                    ))}
                  </ul>
                  {loggedIn ? null : (
                  <button
                    type="button"
                    onClick={() => props.onSubscribe(plan.id)}
                    aria-label={`Assinar o plano ${plan.name}`}
                    className={`mt-6 flex min-h-11 items-center justify-center rounded-[var(--radius)] px-5 py-3 text-center text-sm font-extrabold ${
                      plan.popular
                        ? "bg-[var(--accent)] text-[var(--accent-ink)]"
                        : "border border-[var(--border)] bg-[var(--surface)]"
                    }`}
                  >
                    Assinar
                  </button>
                  )}
                </article>
              ))}
            </div>
          </section>
        </Reveal>

        <Reveal>
          <section
            id="signup"
            aria-label="Assinar o FarolML"
            className="relative mb-14 overflow-hidden rounded-[calc(var(--radius)*1.5)] border border-[var(--cta-border)] bg-[var(--cta-bg)] px-5 py-10 text-center text-[var(--cta-text)] shadow-[0_24px_64px_rgb(0_0_0/0.35)] sm:px-10 sm:py-14"
          >
            <div
              aria-hidden
              className="pointer-events-none absolute inset-x-0 top-0 h-56 bg-[radial-gradient(420px_180px_at_50%_0%,rgb(255_230_0/0.16),transparent_70%)]"
            />
            <div className="relative">
              <FarolAnimated size={84} className="mx-auto block h-[84px] w-[84px] shrink-0 rounded-[calc(var(--radius)*1.25)] shadow-[0_12px_32px_rgb(255_204_0/0.35)] ring-1 ring-white/20" />
              <p className="mt-6 text-xs font-extrabold tracking-[0.18em] text-[var(--cta-accent)] uppercase">
                FarolML
              </p>
              <h2 className="mx-auto mt-2 max-w-2xl text-3xl leading-tight font-extrabold tracking-tight sm:text-4xl">
                Pronto para ganhar a buy box?
              </h2>
              <p className="mx-auto mt-3 max-w-xl text-base leading-relaxed text-[var(--cta-dim)]">
                Assine o FarolML e coloque o preço certo nos seus anúncios —
                com a buy box sob controle, todos os dias.
              </p>
              <div className="mt-8 flex flex-col items-stretch justify-center gap-3 sm:flex-row sm:flex-wrap sm:items-center">
                {loggedIn ? (
                  <button
                    type="button"
                    onClick={props.onOpenPanel}
                    className="flex min-h-12 items-center justify-center rounded-[var(--radius)] bg-[var(--cta-accent)] px-8 py-4 text-base font-extrabold text-[var(--accent-ink)] shadow-[0_12px_32px_rgb(255_230_0/0.22)]"
                  >
                    Acessar o painel
                  </button>
                ) : (
                  <>
                    <button
                      type="button"
                      onClick={() => props.onSubscribe("medium")}
                      className="flex min-h-12 items-center justify-center rounded-[var(--radius)] bg-[var(--cta-accent)] px-8 py-4 text-base font-extrabold text-[var(--accent-ink)] shadow-[0_12px_32px_rgb(255_230_0/0.22)]"
                    >
                      Comprar agora
                    </button>
                    <button
                      type="button"
                      onClick={props.onAdminClick}
                      className="flex min-h-12 items-center justify-center gap-2 rounded-[var(--radius)] border border-white/25 px-6 py-4 text-base font-bold text-[var(--cta-text)]"
                    >
                      <Lock size={17} aria-hidden />
                      Acessar o sistema
                    </button>
                  </>
                )}
              </div>
              <p className="mt-5 text-sm font-semibold text-[var(--cta-dim)]">
                Sem fidelidade · cancele quando quiser
              </p>
            </div>
          </section>
        </Reveal>
      </main>

      <footer className="border-t border-[var(--border)] bg-[var(--surface)]">
        <div className="mx-auto flex w-full max-w-6xl flex-col items-start gap-4 px-4 py-6 sm:flex-row sm:flex-wrap sm:items-center sm:gap-3 sm:px-6">
          <FarolAnimated size={32} decorative className="h-8 w-8 rounded-lg" />
          <p className="w-full min-w-0 text-sm leading-relaxed text-[var(--dim)] sm:w-auto sm:flex-1">
            FarolML — inteligência de preço para quem vende no Mercado Livre: disputa de buy box monitorada em tempo real, perguntas respondidas com aprovação humana e cadastro da foto à publicação.
          </p>
          <button
            type="button"
            onClick={props.onAdminClick}
            aria-label="Acessar o sistema"
            className="flex min-h-11 shrink-0 items-center gap-1.5 self-start rounded-full border border-[var(--border)] bg-[var(--surface)] px-4 text-sm font-bold"
          >
            <Lock size={14} aria-hidden />
            Acessar o sistema
          </button>
        </div>
      </footer>
    </>
  );
}
