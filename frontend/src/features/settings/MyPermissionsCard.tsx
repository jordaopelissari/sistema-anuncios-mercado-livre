import { Check, X } from "lucide-react";
import { PERMISSION_DEFS } from "./permission-defs";
import { type UserPermissions } from "../../lib/app-helpers";

export function MyPermissionsCard(props: { permissions: UserPermissions }) {
  return (
    <div aria-label="Suas permissões">
      <p className="text-sm leading-relaxed text-[var(--dim)]">
        O que o super usuário de controle desta conta liberou para o
        seu usuário. O cadastro padrão é só dele; a cor (aparência)
        você muda quando quiser, no botão de sol/lua do painel.
      </p>
      <ul className="mt-3 flex flex-col gap-1.5 text-sm">
        {PERMISSION_DEFS.map((def) => {
          const allowed = props.permissions[def.key];
          return (
            <li key={def.key} className="flex items-center gap-2">
              <span
                className={`flex h-5 w-5 shrink-0 items-center justify-center rounded-full ${
                  allowed
                    ? "bg-[var(--success-soft)] text-[var(--success)] "
                    : "bg-[var(--bg)] text-[var(--dim)]"
                }`}
              >
                {allowed ? (
                  <Check size={13} aria-hidden />
                ) : (
                  <X size={13} aria-hidden />
                )}
              </span>
              {def.label}
              <span className="text-xs text-[var(--dim)]">
                {allowed ? "· liberado" : "· não liberado"}
              </span>
            </li>
          );
        })}
      </ul>
    </div>
  );
}

