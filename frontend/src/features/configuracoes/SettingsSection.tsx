import { type ReactNode } from "react";
import { ChevronDown, Lock } from "lucide-react";

// One function of the settings page, as a collapsible row: every
// function is listed here, but none of them starts open — tapping the
// header opens that one (and closes the others), tapping again shrinks
// it back and hides the content. That keeps the page short no matter
// how big the functions get.
export function SettingsSection(props: {
  icon: ReactNode;
  title: string;
  summary: string;
  open: boolean;
  locked?: boolean;
  onToggle: () => void;
  children: ReactNode;
}) {
  return (
    <section className="overflow-hidden rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)]">
      <button
        type="button"
        onClick={props.onToggle}
        aria-expanded={props.open}
        aria-label={`${props.open ? "Fechar" : "Abrir"} ${props.title}`}
        className="flex w-full items-center gap-3 px-4 py-3.5 text-left menu-item"
      >
        <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-[var(--bg)]">
          {props.icon}
        </span>
        <span className="min-w-0 flex-1">
          <span className="flex items-center gap-1.5 text-sm font-extrabold">
            <span className="truncate">{props.title}</span>
            {props.locked ? (
              <Lock size={13} aria-hidden className="shrink-0 text-[var(--dim)]" />
            ) : null}
          </span>
          <span className="mt-0.5 block truncate text-xs text-[var(--dim)]">
            {props.summary}
          </span>
        </span>
        <ChevronDown
          size={18}
          aria-hidden
          className={`shrink-0 text-[var(--dim)] transition-transform ${
            props.open ? "rotate-180" : ""
          }`}
        />
      </button>
      {props.open ? (
        <div className="border-t border-[var(--border)] px-4 py-4">
          {props.children}
        </div>
      ) : null}
    </section>
  );
}
