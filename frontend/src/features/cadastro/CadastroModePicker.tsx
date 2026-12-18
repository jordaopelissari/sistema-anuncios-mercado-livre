import { ArrowLeft, ArrowRight, Barcode, Camera, Hash, LogOut, Trophy } from "lucide-react";
import { START_FIELDS, type StartField } from "../../lib/app-helpers";
import { ScreenTutorial } from "../tutorial/ScreenTutorial";
import { LockedPlanCard } from "../planos/LockedPlanCard";

// Opening step of a NEW ad: the user picks how the part enters the
// cadastro right here, instead of depending only on the configured
// initial field. The configuration stays as the pre-selected default
// (marked on its card); picking another card switches the flow for
// this ad only, without touching the settings. Editing an existing
// ad skips this step and keeps the configured mode. Besides the three
// configured start fields there is a fourth door that is never the
// configured default: searching the Mercado Livre catalog sheet
// (buy box) and publishing linked to it.
export type CadastroMode = StartField | "catalogo";
const MODE_ICONS: Record<StartField, typeof Camera> = {
  fotos: Camera,
  codigo_barras: Barcode,
  sku: Hash,
};

export function CadastroModePicker(props: {
  storeId: string;
  defaultMode: StartField;
  /** Plan doors: above the plan the door shows locked, never gone. */
  plan: string;
  canUseAiPhoto: boolean;
  canUseBarcode: boolean;
  canUseCatalogDispute: boolean;
  onChoose: (mode: CadastroMode) => void;
  onBack: () => void;
  onLogout: () => void;
}) {
  return (
    <>
      <div className="bg-[var(--header-bg)] text-[var(--header-text)]">
        <div className="mx-auto w-full max-w-5xl px-4 pt-safe pb-5">
          <div className="mt-4 flex items-center gap-3">
            <button
              type="button"
              onClick={props.onBack}
              aria-label="Voltar à página inicial do painel"
              className="group flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--header-border)] px-3 py-2 text-sm font-bold"
            >
              <ArrowLeft
                size={16}
                aria-hidden
                className="transition-transform duration-200 group-hover:-translate-x-1"
              />
              Voltar
            </button>
            <div className="min-w-0 flex-1">
              <h1 className="truncate text-lg leading-tight font-extrabold">
                Novo anúncio
              </h1>
              <p className="truncate text-xs opacity-70">
                Escolha como a peça entra neste cadastro.
              </p>
            </div>
            <button
              type="button"
              onClick={props.onLogout}
              aria-label="Sair da área do admin"
              className="flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--header-border)] px-3 py-2 text-sm font-bold"
            >
              <LogOut size={16} aria-hidden />
              Sair
            </button>
          </div>
        </div>
      </div>

      <main className="mx-auto w-full max-w-5xl px-4 pt-5 pb-10">
        <div className="mx-auto w-full max-w-2xl rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-5">
          <h2 className="text-base font-extrabold">
            Como você quer cadastrar?
          </h2>
          <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
            O modo marcado como padrão vem das configurações, mas vale só
            para este anúncio: escolha outro aqui quando a peça pedir,
            sem precisar mudar a configuração.
          </p>

          <div className="mt-4 flex flex-col gap-3">
            {START_FIELDS.map((field) => {
              const ModeIcon = MODE_ICONS[field.key];
              const isDefault = field.key === props.defaultMode;
              const locked =
                (field.key === "fotos" && !props.canUseAiPhoto) ||
                (field.key === "codigo_barras" && !props.canUseBarcode);
              if (locked)
                return (
                  <LockedPlanCard
                    key={field.key}
                    title={field.label}
                    text={field.hint}
                    plan={props.plan}
                    requiredPlan={
                      field.key === "fotos" ? "complete" : "medium"
                    }
                  />
                );
              return (
                <button
                  key={field.key}
                  type="button"
                  onClick={() => props.onChoose(field.key)}
                  className={`group flex w-full items-start gap-3 rounded-[var(--radius)] border p-4 text-left transition duration-200 hover:-translate-y-0.5 hover:shadow-lg ${
                    isDefault
                      ? "border-[var(--accent-strong)] bg-[var(--accent)]/10"
                      : "border-[var(--border)] hover:border-[var(--accent-strong)]"
                  }`}
                >
                  <span
                    className={`flex shrink-0 items-center justify-center rounded-full p-2.5 ${
                      isDefault
                        ? "bg-[var(--accent)] text-[var(--accent-ink)]"
                        : "bg-[var(--accent-soft)] text-[var(--text)]"
                    }`}
                  >
                    <ModeIcon size={22} aria-hidden />
                  </span>
                  <span className="min-w-0 flex-1">
                    <span className="flex flex-wrap items-center gap-2 text-base font-extrabold">
                      {field.label}
                      {isDefault ? (
                        <span className="rounded-full bg-[var(--accent)] px-2 py-0.5 text-xs font-bold text-[var(--accent-ink)]">
                          Padrão das configurações
                        </span>
                      ) : null}
                    </span>
                    <span className="mt-1 block text-sm leading-relaxed text-[var(--dim)]">
                      {field.hint}
                    </span>
                  </span>
                  <ArrowRight
                    size={19}
                    aria-hidden
                    className="mt-1 shrink-0 opacity-50 transition duration-200 group-hover:translate-x-1 group-hover:opacity-100"
                  />
                </button>
              );
            })}
            {!props.canUseCatalogDispute ? (
              <LockedPlanCard
                title="Buscar no catálogo (buy box)"
                text="Produto novo que já tem página no Mercado Livre: publique ligado à ficha e dispute o destaque da página."
                plan={props.plan}
                requiredPlan="medium"
              />
            ) : (
            <button
              type="button"
              onClick={() => props.onChoose("catalogo")}
              className="group flex w-full items-start gap-3 rounded-[var(--radius)] border border-[var(--border)] p-4 text-left transition duration-200 hover:-translate-y-0.5 hover:border-[var(--accent-strong)] hover:shadow-lg"
            >
              <span className="flex shrink-0 items-center justify-center rounded-full bg-[var(--accent-soft)] p-2.5 text-[var(--text)]">
                <Trophy size={22} aria-hidden />
              </span>
              <span className="min-w-0 flex-1">
                <span className="flex flex-wrap items-center gap-2 text-base font-extrabold">
                  Buscar no catálogo (buy box)
                </span>
                <span className="mt-1 block text-sm leading-relaxed text-[var(--dim)]">
                  Produto novo que já tem página no Mercado Livre: consulte
                  a ficha pelo nome e publique ligado a ela, disputando o
                  destaque da página. Título, foto e especificações vêm da
                  ficha — você só define preço, estoque e frete.
                </span>
              </span>
              <ArrowRight
                size={19}
                aria-hidden
                className="mt-1 shrink-0 opacity-50 transition duration-200 group-hover:translate-x-1 group-hover:opacity-100"
              />
            </button>
            )}
          </div>
        </div>
      </main>
      <ScreenTutorial storeId={props.storeId} tutorial="novo-anuncio" />
    </>
  );
}
