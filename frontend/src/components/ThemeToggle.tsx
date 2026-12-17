import { useCallback, useEffect, useState } from "react";
import { Moon, Sun } from "lucide-react";
import { type Appearance } from "../lib/app-helpers";

/* Theme toggle, Muse-style (Jordao, 2026-12-17): one discreet
   sun/moon button in the top bar — public home and logged-in panel —
   instead of a Configurações section. The preference belongs to the
   person on this device, not to the store/admin: it lives in
   localStorage, starts dark ("preto", the FarolML identity), and
   applies at once everywhere through data-appearance on <html>
   (theme.css keys every token off it). No release, no server round
   trip. index.html applies the saved choice before first paint, so
   there is no flash of the wrong theme. */
const APPEARANCE_KEY = "farolml-appearance";
const APPEARANCE_EVENT = "farolml-appearance-change";

function readAppearance(): Appearance {
  try {
    return window.localStorage.getItem(APPEARANCE_KEY) === "branco"
      ? "branco"
      : "preto";
  } catch {
    return "preto";
  }
}

export function useAppearance(): [Appearance, () => void] {
  const [appearance, setAppearance] = useState<Appearance>(readAppearance);

  // Apply on <html> — home, panel and every logged-in screen read the
  // same tokens from there.
  useEffect(() => {
    document.documentElement.dataset.appearance = appearance;
  }, [appearance]);

  // Keep every mounted toggle (and other tabs) in sync.
  useEffect(() => {
    const sync = () => setAppearance(readAppearance());
    window.addEventListener(APPEARANCE_EVENT, sync);
    window.addEventListener("storage", sync);
    return () => {
      window.removeEventListener(APPEARANCE_EVENT, sync);
      window.removeEventListener("storage", sync);
    };
  }, []);

  const toggle = useCallback(() => {
    const next: Appearance =
      readAppearance() === "preto" ? "branco" : "preto";
    try {
      window.localStorage.setItem(APPEARANCE_KEY, next);
    } catch {
      // storage unavailable — the choice lasts for this mount only
    }
    setAppearance(next);
    window.dispatchEvent(new Event(APPEARANCE_EVENT));
  }, []);

  return [appearance, toggle];
}

export function ThemeToggle(props: {
  appearance: Appearance;
  onToggle: () => void;
}) {
  const dark = props.appearance === "preto";
  const label = dark ? "Usar tema claro" : "Usar tema escuro";
  return (
    <button
      type="button"
      onClick={props.onToggle}
      aria-label={label}
      aria-pressed={!dark}
      title={label}
      className="flex h-11 w-11 shrink-0 items-center justify-center rounded-full border border-[var(--header-border)] bg-[var(--surface)] text-[var(--header-text)] transition-transform duration-200 hover:scale-105 active:scale-95"
    >
      {dark ? (
        <Sun size={19} aria-hidden />
      ) : (
        <Moon size={19} aria-hidden />
      )}
    </button>
  );
}
