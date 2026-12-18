import { Lock, TrendingUp } from "lucide-react";
import { nextPlan, planName } from "./plans";

// Função fora do plano NÃO some: aparece bloqueada, com o nome do
// plano que a libera — é o gancho de venda (Jordao, 2026-12-17).
// Usado nos cartões do Novo anúncio e nos botões do painel.
export function LockedPlanCard(props: {
  title: string;
  text: string;
  /** Plano atual da loja (basic | medium | complete). */
  plan: string;
  /** Plano que libera a função. */
  requiredPlan: string;
  compact?: boolean;
}) {
  const upgrade = nextPlan(props.plan);
  return (
    <div
      aria-label={`${props.title} — função do plano ${planName(props.requiredPlan)}`}
      className={`flex w-full items-start gap-3 rounded-[var(--radius)] border border-dashed border-[var(--border)] bg-[var(--surface)] text-left opacity-90 ${
        props.compact ? "p-3" : "p-4"
      }`}
    >
      <span className="flex shrink-0 items-center justify-center rounded-full bg-[var(--accent-soft)] p-2.5 text-[var(--text)]">
        <Lock size={20} aria-hidden />
      </span>
      <span className="min-w-0 flex-1">
        <span className="flex flex-wrap items-center gap-2 text-base font-extrabold">
          {props.title}
          <span className="rounded-full bg-[var(--accent)] px-2 py-0.5 text-xs font-bold text-[var(--accent-ink)]">
            Plano {planName(props.requiredPlan)}
          </span>
        </span>
        <span className="mt-1 block text-sm leading-relaxed text-[var(--dim)]">
          {props.text}
        </span>
        <span className="mt-2 flex items-center gap-1.5 text-sm font-bold text-[var(--accent-strong)]">
          <TrendingUp size={15} aria-hidden />
          {upgrade
            ? `Suba para o plano ${upgrade.name} para liberar`
            : `Disponível no plano ${planName(props.requiredPlan)}`}
        </span>
      </span>
    </div>
  );
}
