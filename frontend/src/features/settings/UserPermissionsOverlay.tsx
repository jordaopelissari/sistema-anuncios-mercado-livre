import { useEffect } from "react";
import { BodyPortal } from "../../components/shared";
import { X } from "lucide-react";
import { PERMISSION_DEFS, permissionSummary } from "./permission-defs";
import { type UserPermissions } from "../../lib/app-helpers";

export function UserPermissionsOverlay(props: {
  user: UserPermissions;
  canManage: boolean;

  readOnlyNote: string;
  pending: boolean;
  hasError: boolean;
  onToggle: (
    user: UserPermissions,
    def: (typeof PERMISSION_DEFS)[number],
  ) => void;
  onClose: () => void;
}) {
  const user = props.user;

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") props.onClose();
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [props]);

  return (
    <BodyPortal>
      <div
        className="fixed inset-0 z-[100] flex items-end justify-center bg-black/50 p-4 sm:items-center"
        role="dialog"
        aria-modal="true"
        aria-label={`Liberações do usuário ${user.username}`}
        onClick={(event) => {

          if (event.target === event.currentTarget) props.onClose();
        }}
      >
        <div className="flex max-h-[88vh] w-full max-w-lg flex-col rounded-[var(--radius)] bg-[var(--surface)] p-5">
          <div className="flex items-start justify-between gap-3">
            <div className="min-w-0">
              <p className="truncate text-base font-extrabold">
                Liberações de {user.username}
              </p>
              <p className="mt-0.5 text-xs text-[var(--dim)]">
                Usuário desta conta · hoje ele {permissionSummary(user)}.
                {user.email ? (
                  <>
                    {" "}
                    · E-mail: <strong>{user.email}</strong>
                  </>
                ) : null}
              </p>
            </div>
            <button
              type="button"
              onClick={props.onClose}
              aria-label={`Fechar liberações de ${user.username}`}
              data-tooltip={`Fechar liberações de ${user.username}`}
              className="btn-icon flex h-8 w-8 shrink-0 items-center justify-center rounded-full border border-[var(--border)]"
            >
              <X size={16} aria-hidden />
            </button>
          </div>
          <p className="mt-3 text-sm leading-relaxed text-[var(--dim)]">
            {props.canManage
              ? "Toque em qualquer ponto de uma função — no nome dela ou no interruptor — para ligar ou desligar o que este usuário pode ver e fazer nesta conta. Cada mudança salva na hora e vale só para ele — os outros usuários não mudam."
              : (props.readOnlyNote ||
                "Somente o super usuário de controle desta conta faz as liberações — aqui você só acompanha o que está liberado para este usuário.")}
          </p>
          <div className="mt-2 overflow-y-auto">
            <div className="flex flex-col divide-y divide-[var(--border)]">
              {PERMISSION_DEFS.map((def) => (

                <button
                  key={def.key}
                  type="button"
                  role="switch"
                  aria-checked={user[def.key]}
                  aria-label={`${def.label} para o usuário ${user.username}`}
                  disabled={!props.canManage || props.pending}
                  onClick={() => props.onToggle(user, def)}
                  className="menu-item flex w-full touch-manipulation items-center justify-between gap-3 py-3 text-left enabled:cursor-pointer enabled:active:bg-[var(--bg)]"
                >
                  <span className="min-w-0">
                    <span className="block text-sm font-semibold">
                      {def.label}
                    </span>
                    <span className="mt-0.5 block text-xs leading-relaxed text-[var(--dim)]">
                      {def.hint}
                    </span>
                  </span>
                  <span
                    aria-hidden
                    className={`relative h-10 w-[72px] shrink-0 rounded-full transition-colors ${
                      !props.canManage ? "opacity-60" : ""
                    } ${
                      user[def.key]
                        ? "bg-[var(--success)]"
                        : "bg-[var(--neutral-soft)]"
                    }`}
                  >
                    <span
                      className={`absolute top-1 h-8 w-8 rounded-full bg-white shadow transition-all ${
                        user[def.key] ? "left-9" : "left-1"
                      }`}
                    />
                  </span>
                </button>
              ))}
            </div>
            {props.hasError ? (
              <p className="mt-2 text-sm text-[var(--danger)]">
                Não foi possível salvar a liberação. Tente de novo.
              </p>
            ) : null}
          </div>
          <button
            type="button"
            onClick={props.onClose}
            className="mt-4 w-full shrink-0 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 font-bold text-[var(--accent-ink)]"
          >
            Pronto
          </button>
        </div>
      </div>
    </BodyPortal>
  );
}
