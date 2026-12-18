import { useMemo, useState } from "react";
import { Check, Copy, Eye } from "lucide-react";

// Preview of the ad's final HTML (visual identity + description in the
// middle), behind the "Ver como ficou" button — available before saving,
// while registering the ad. The HTML renders inside an iframe with a bare
// `sandbox` attribute — no scripts, no same-origin access — and the copy
// button copies the exact code to paste into the Mercado Livre
// description.
//
// The stored template is only an HTML fragment (often a fixed 760px-wide
// block with a freight table). Dropping that fragment straight into
// `srcDoc` leaves the iframe document without a viewport and lets the
// table's min-content width push the block wider than a phone, which
// rendered as a narrow squeezed column with horizontal scrolling in
// production (Jordao, 2026-12-18). The preview therefore wraps the
// fragment in a complete document with a device-width viewport and a
// small responsive stylesheet. That stylesheet exists ONLY in the
// preview: the copied/published HTML stays byte-for-byte the stored
// template.
const PREVIEW_DOCUMENT_STYLE = `
  *, *::before, *::after { box-sizing: border-box; }
  html, body {
    margin: 0;
    padding: 0;
    width: 100%;
    max-width: 100%;
    overflow-x: hidden;
    background: #fff;
  }
  body {
    overflow-wrap: break-word;
  }
  body > * {
    max-width: 100% !important;
    margin-left: auto !important;
    margin-right: auto !important;
  }
  img, video, iframe, svg, canvas {
    max-width: 100% !important;
    height: auto !important;
  }
  table {
    width: 100% !important;
    max-width: 100% !important;
    table-layout: fixed;
  }
  th, td {
    overflow-wrap: anywhere;
    word-break: break-word;
  }
  pre {
    max-width: 100%;
    white-space: pre-wrap;
    overflow-wrap: anywhere;
  }
`;

export function buildAdHtmlPreviewDocument(html: string): string {
  return [
    "<!doctype html>",
    '<html lang="pt-BR">',
    "<head>",
    '<meta charset="utf-8" />',
    '<meta name="viewport" content="width=device-width, initial-scale=1" />',
    `<style>${PREVIEW_DOCUMENT_STYLE}</style>`,
    "</head>",
    `<body>${html}</body>`,
    "</html>",
  ].join("\n");
}

export function AdHtmlPreview(props: {
  html: string;
  startOpen?: boolean;
  // `tall`: the rendered-HTML iframe grows well beyond the standard
  // preview height — used in the ad-description overlay, where the
  // panel sits at the top of the screen and the preview gets as much
  // room as possible (a little over half the viewport height on the
  // phone, 384px on larger screens).
  tall?: boolean;
}) {
  const [open, setOpen] = useState(props.startOpen ?? false);
  const [copied, setCopied] = useState(false);
  const previewDocument = useMemo(
    () => buildAdHtmlPreviewDocument(props.html),
    [props.html],
  );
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
    <div className="min-w-0 max-w-full">
      <button
        type="button"
        onClick={() => setOpen((value) => !value)}
        aria-expanded={open}
        className="flex min-h-11 items-center gap-1.5 rounded-full bg-[var(--text)] px-3.5 py-2 text-xs font-bold text-[var(--bg)]"
      >
        <Eye size={14} aria-hidden />
        {open ? "Ocultar como ficou" : "Ver como ficou"}
      </button>
      {open ? (
        <div className="mt-2.5 min-w-0 max-w-full">
          <iframe
            title="Pré-visualização do HTML do anúncio"
            srcDoc={previewDocument}
            sandbox=""
            scrolling="auto"
            className={`${props.tall ? "h-[56dvh] min-h-80 sm:h-96 sm:min-h-0" : "h-72"} block w-full max-w-full rounded-lg border border-[var(--border)] bg-white shadow-inner`}
          />
          <div className="mt-2 flex flex-wrap items-center gap-2">
            <button
              type="button"
              onClick={copyHtml}
              className="flex min-h-11 items-center gap-1.5 rounded-full border border-[var(--border)] px-3 py-1.5 text-xs font-bold"
            >
              {copied ? (
                <Check size={13} aria-hidden />
              ) : (
                <Copy size={13} aria-hidden />
              )}
              {copied ? "HTML copiado!" : "Copiar HTML do anúncio"}
            </button>
            <span className="min-w-0 text-xs text-[var(--dim)]">
              É este código que entra na descrição do Mercado Livre.
            </span>
          </div>
        </div>
      ) : null}
    </div>
  );
}
