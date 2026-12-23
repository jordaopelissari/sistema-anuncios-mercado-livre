import { useEffect, useId, useRef, type ReactNode } from "react";
import { Loader2, TriangleAlert } from "lucide-react";
import { BodyPortal } from "./shared";

const FOCUSABLE_SELECTOR =
  'button:not([disabled]), [href], input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])';

export function ConfirmDialog(props: {
  title: string;
  description: ReactNode;
  confirmLabel: string;
  cancelLabel?: string;
  pending?: boolean;
  pendingLabel?: string;
  error?: string | null;
  destructive?: boolean;
  onCancel: () => void;
  onConfirm: () => void;
}) {
  const titleId = useId();
  const descriptionId = useId();
  const dialogRef = useRef<HTMLDivElement | null>(null);
  const cancelRef = useRef<HTMLButtonElement | null>(null);
  const cancelHandlerRef = useRef(props.onCancel);
  const pendingRef = useRef(props.pending ?? false);
  cancelHandlerRef.current = props.onCancel;
  pendingRef.current = props.pending ?? false;

  useEffect(() => {
    const previouslyFocused =
      document.activeElement instanceof HTMLElement
        ? document.activeElement
        : null;
    cancelRef.current?.focus();

    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        if (pendingRef.current) return;
        event.preventDefault();
        cancelHandlerRef.current();
        return;
      }
      if (event.key !== "Tab") return;
      const dialog = dialogRef.current;
      if (!dialog) return;
      const focusable = Array.from(
        dialog.querySelectorAll<HTMLElement>(FOCUSABLE_SELECTOR),
      ).filter((element) => element.getClientRects().length > 0);
      if (focusable.length === 0) {
        event.preventDefault();
        return;
      }
      const first = focusable[0]!;
      const last = focusable[focusable.length - 1]!;
      const active = document.activeElement;
      if (event.shiftKey && (active === first || !dialog.contains(active))) {
        event.preventDefault();
        last.focus();
      } else if (!event.shiftKey && (active === last || !dialog.contains(active))) {
        event.preventDefault();
        first.focus();
      }
    };

    window.addEventListener("keydown", onKeyDown);
    return () => {
      window.removeEventListener("keydown", onKeyDown);
      if (previouslyFocused?.isConnected) previouslyFocused.focus();
    };
  }, []);

  useEffect(() => {
    if (!props.pending && document.activeElement === document.body) {
      cancelRef.current?.focus();
    }
  }, [props.pending]);

  const pending = props.pending ?? false;

  return (
    <BodyPortal>
      <div
        className="fixed inset-0 z-[100] flex items-end justify-center bg-black/55 p-4 pt-[max(1rem,env(safe-area-inset-top))] pr-[max(1rem,env(safe-area-inset-right))] pb-[max(1rem,env(safe-area-inset-bottom))] pl-[max(1rem,env(safe-area-inset-left))] sm:items-center"
        onClick={(event) => {
          if (!pending && event.target === event.currentTarget) {
            props.onCancel();
          }
        }}
      >
        <div
          ref={dialogRef}
          role="alertdialog"
          aria-modal="true"
          aria-labelledby={titleId}
          aria-describedby={descriptionId}
          className="max-h-[calc(100dvh-2rem)] w-full max-w-sm overflow-y-auto rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-5 text-[var(--text)] shadow-2xl"
        >
          <div className="flex items-start gap-3">
            <span
              aria-hidden
              className={`flex h-10 w-10 shrink-0 items-center justify-center rounded-full ${
                props.destructive
                  ? "bg-[var(--danger-soft)] text-[var(--danger)]"
                  : "bg-[var(--warning-soft)] text-[var(--warning)]"
              }`}
            >
              <TriangleAlert size={19} />
            </span>
            <div className="min-w-0">
              <p
                id={titleId}
                className="text-base font-extrabold break-words [overflow-wrap:anywhere]"
              >
                {props.title}
              </p>
              <p
                id={descriptionId}
                className="mt-1.5 text-sm leading-relaxed break-words text-[var(--dim)] [overflow-wrap:anywhere]"
              >
                {props.description}
              </p>
            </div>
          </div>
          {props.error ? (
            <p
              role="alert"
              className="mt-3 rounded-lg bg-[var(--danger-soft)] px-3 py-2.5 text-sm font-semibold break-words text-[var(--danger)] [overflow-wrap:anywhere]"
            >
              {props.error}
            </p>
          ) : null}
          <div className="mt-5 flex flex-col-reverse gap-2 sm:flex-row">
            <button
              ref={cancelRef}
              type="button"
              onClick={props.onCancel}
              disabled={pending}
              className="min-h-11 w-full flex-1 rounded-[var(--radius)] border border-[var(--border)] px-3 py-2.5 text-sm font-bold disabled:opacity-60 sm:w-auto"
            >
              {props.cancelLabel ?? "Cancelar"}
            </button>
            <button
              type="button"
              onClick={props.onConfirm}
              disabled={pending}
              aria-busy={pending || undefined}
              className={`flex min-h-11 w-full flex-1 items-center justify-center gap-2 rounded-[var(--radius)] px-3 py-2.5 text-center text-sm leading-tight font-bold disabled:opacity-60 sm:w-auto ${
                props.destructive
                  ? "border border-[var(--danger-border)] bg-[var(--danger-soft)] text-[var(--danger)]"
                  : "bg-[var(--accent)] text-[var(--accent-ink)]"
              }`}
            >
              {pending ? (
                <Loader2 size={16} aria-hidden className="animate-spin" />
              ) : null}
              {pending
                ? (props.pendingLabel ?? "Aguarde…")
                : props.confirmLabel}
            </button>
          </div>
        </div>
      </div>
    </BodyPortal>
  );
}
