import { Lock } from "lucide-react";

// Shown in place of a settings section the logged-in user cannot change:
// store-level defaults (banner, cadastro padrão) are admin-only, and the
// visual identity needs its own release.
export function LockedSettingsCard(props: { title: string; text: string }) {
  void props.title;
  return (
    <p className="flex items-start gap-2 text-sm leading-relaxed text-[var(--dim)]">
      <Lock size={16} aria-hidden className="mt-0.5 shrink-0" />
      {props.text}
    </p>
  );
}
