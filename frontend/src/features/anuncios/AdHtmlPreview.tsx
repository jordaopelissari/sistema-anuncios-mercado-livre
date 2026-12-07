import { useState } from "react";
import { Check, Copy, Eye } from "lucide-react";

// Preview of the ad's final HTML (visual identity + description in the
// middle), behind the "Ver como ficou" button — available before saving,
// while registering the ad. The HTML renders inside an iframe with a bare
// `sandbox` attribute — no scripts, no same-origin access — and the copy
// button copies the exact code to paste into the Mercado Livre
// description.
export function AdHtmlPreview(props: {
  html: string;
  startOpen?: boolean;
  // `tall`: the rendered-HTML iframe grows well beyond the standard
  // preview height — used in the ad-description overlay, where the
  // panel sits at the top of the screen and the preview gets as much
  // room as possible (52% of the viewport height on the phone, 384px
  // on larger screens).
  tall?: boolean;
}) {
  const [open, setOpen] = useState(props.startOpen ?? false);
  const [copied, setCopied] = useState(false);
  async function copyHtml() {
    try {
      await navigator.clipboard.writeText(props.html);
      setCopied(true);
      window.setTimeout(() => setCopied(false), 2000);
    } catch {
      setCopied(false);
    }
  }
  return (
    <div>
      <button
        type="button"
        onClick={() => setOpen((value) => !value)}
        aria-expanded={open}
        className="flex items-center gap-1.5 rounded-full bg-[var(--text)] px-3.5 py-2 text-xs font-bold text-[var(--bg)]"
      >
        <Eye size={14} aria-hidden />
        {open ? "Ocultar como ficou" : "Ver como ficou"}
      </button>
      {open ? (
        <div className="mt-2.5">
          <iframe
            title="Pré-visualização do HTML do anúncio"
            srcDoc={props.html}
            sandbox=""
            className={`${props.tall ? "h-[52dvh] sm:h-96" : "h-72"} w-full rounded-lg border border-[var(--border)] bg-white`}
          />
          <div className="mt-2 flex items-center gap-2">
            <button
              type="button"
              onClick={copyHtml}
              className="flex items-center gap-1.5 rounded-full border border-[var(--border)] px-3 py-1.5 text-xs font-bold"
            >
              {copied ? (
                <Check size={13} aria-hidden />
              ) : (
                <Copy size={13} aria-hidden />
              )}
              {copied ? "HTML copiado!" : "Copiar HTML do anúncio"}
            </button>
            <span className="text-xs text-[var(--dim)]">
              É este código que entra na descrição do Mercado Livre.
            </span>
          </div>
        </div>
      ) : null}
    </div>
  );
}

// The description of a saved ad, rebuilt from what the panel stores: the
// title, the part codes and the price, closing with "Vendedor Allef".
