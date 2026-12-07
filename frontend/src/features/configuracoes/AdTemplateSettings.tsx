import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { AlertTriangle } from "lucide-react";
import { api } from "../../api/client";
import { AdHtmlPreview } from "../anuncios/AdHtmlPreview";
import { FIELDS, buildAdHtml, type AdTemplate } from "../../lib/app-helpers";

// Visual identity of the ads: an HTML model (with {{descricao}} in the
// middle) plus the standard blocks repeated in every ad. The whole HTML
// filling is an advanced-use option — it can be turned off, and then ads
// go out with the plain description only.
export function AdTemplateSettings(props: { template: AdTemplate }) {
  const queryClient = useQueryClient();
  const [enabled, setEnabled] = useState(props.template.enabled);
  const [html, setHtml] = useState(props.template.html);
  // Outcome of the last identity save, AS VALIDATED BY THE BACKEND and
  // returned by updateSettings: "changed" when the backend answered
  // template_changed (the identity in force is a new version — the panel
  // updates at once, but ads already published on Mercado Livre keep
  // the version and switch state they were published with), "same" when
  // it answered there was no change, null before any save in this
  // visit. The front-end never compares the HTML itself. (MVP mock:
  // the backend always answers "changed" on an identity save.)
  const [saveResult, setSaveResult] = useState<"changed" | "same" | null>(
    null,
  );
  const [savedVersion, setSavedVersion] = useState<number | null>(null);

  const mutation = useMutation({
    mutationFn: async (vars: {
      adTemplateEnabled?: boolean;
      adTemplateHtml?: string;
    }) => await api.updateSettings(vars),
    onSuccess: (data, vars) => {
      if (
        vars.adTemplateHtml !== undefined ||
        vars.adTemplateEnabled !== undefined
      ) {
        setSaveResult(data.template_changed ? "changed" : "same");
        setSavedVersion(data.template_version);
      }
      queryClient.invalidateQueries({ queryKey: ["settings"] });
      // An identity save changes which published ads the backend
      // flags template_outdated: EVERY published ad falls behind
      // the new version — including the ones just republished under
      // the previous version. The Painel's "Republicar identidade"
      // button and its count, the cards' badges and the queue all
      // read that flag from the ads list, so the list is
      // invalidated together with the settings; entering the
      // Painel also runs a fresh ads search (see the effect in
      // App), so the button and the count are right as soon as he
      // comes back.
      queryClient.invalidateQueries({ queryKey: ["ads"] });
      queryClient.invalidateQueries({ queryKey: ["republish-queue"] });
      queryClient.invalidateQueries({ queryKey: ["republish-count"] });
    },
    onError: () => {},
  });

  const localTemplate: AdTemplate = {
    enabled,
    html,
    version: props.template.version,
  };
  const sampleText = [
    "Farol principal com máscara negra Fiat Uno 2011 a 2016, lado esquerdo.",
    "",
    "Peça usada, conferida e revisada pela nossa equipe — você recebe exatamente a peça das fotos.",
    "",
    "Vendedor Allef",
  ].join("\n");
  const previewHtml = buildAdHtml(localTemplate, sampleText);

  const inputClass =
    "w-full rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm";
  const labelClass = "block text-xs font-bold tracking-wide uppercase text-[var(--dim)]";

  return (
    <div aria-label="Configurações da identidade visual dos anúncios">
      <p className="text-sm leading-relaxed text-[var(--dim)]">
        É um HTML só, sem partes separadas: tudo vai dentro dele — o
        cabeçalho da loja, a descrição de cada peça no meio e o que é geral
        em todo anúncio, como frete, envio, garantia, pagamento e
        devoluções. É esse mesmo HTML que monta a descrição dos anúncios:
        mexeu nele aqui, já aparece nos produtos do painel.
      </p>

      {/* Advanced-use switch: with it off, ads go out with the plain
          description only — and the HTML itself is hidden, not just
          disabled. */}
      <div className="mt-4 flex items-center justify-between gap-3 rounded-lg bg-[var(--bg)] px-3 py-3">
        <div className="min-w-0">
          <p className="text-sm font-bold">Uso avançado: preencher com o HTML</p>
          <p className="mt-0.5 text-xs leading-relaxed text-[var(--dim)]">
            {enabled
              ? "Ligado: a revisão de cada anúncio monta o HTML completo, com o texto da peça no meio do modelo, pronto para copiar."
              : "Desligado: os anúncios saem só com a descrição em texto, e o HTML fica escondido — não entra em nenhum anúncio."}
          </p>
        </div>
        <button
          type="button"
          role="switch"
          aria-checked={enabled}
          aria-label="Habilitar o preenchimento do anúncio com o HTML da identidade visual"
          disabled={mutation.isPending}
          onClick={() => {
            const next = !enabled;
            setEnabled(next);
            mutation.mutate({ adTemplateEnabled: next });
          }}
          className={`relative h-8 w-14 shrink-0 rounded-full transition-colors disabled:opacity-60 ${
            enabled ? "bg-emerald-500" : "bg-zinc-400 dark:bg-zinc-600"
          }`}
        >
          <span
            aria-hidden
            className={`absolute top-1 h-6 w-6 rounded-full bg-white shadow transition-all ${
              enabled ? "left-7" : "left-1"
            }`}
          />
        </button>
      </div>

      {/* Save feedback, from the backend's validation (shown whether
          the HTML is on or off: flipping the switch is an identity
          change too). */}
      {saveResult === "changed" ? (
        <p className="mt-4 flex items-start gap-2 rounded-lg bg-amber-50 px-3 py-2.5 text-sm leading-relaxed text-amber-900 dark:bg-amber-950 dark:text-amber-200">
          <AlertTriangle size={16} aria-hidden className="mt-0.5 shrink-0" />
          <span>
            <strong>Houve alteração na identidade visual</strong> — o
            backend validou a mudança e ela já vale aqui no painel, como
            a versão {savedVersion ?? props.template.version}. Mas a
            publicação no Mercado Livre{" "}
            <strong>não foi alterada</strong>: os anúncios já publicados
            continuam com a versão e o estado do HTML (ligado/desligado)
            de quando foram publicados, diferentes dos atuais — no
            Painel, cada publicado mostra o aviso de “versão diferente”
            no cartão e na descrição. Para valer lá, a descrição de cada
            anúncio precisa ser atualizada na publicação (mock: nada é
            enviado ao Mercado Livre; neste mock, o backend responde
            “houve alteração” a todo salvamento da identidade — a
            comparação de verdade vem com o backend definitivo).
          </span>
        </p>
      ) : null}
      {saveResult === "same" ? (
        <p className="mt-4 text-sm font-semibold text-emerald-600 dark:text-emerald-400">
          Salvo — o backend informou que a identidade não mudou.
        </p>
      ) : null}

      {enabled ? (
        <div className="mt-4 flex flex-col gap-3.5">
          <div>
            <label htmlFor="tpl-html" className={labelClass}>HTML do anúncio (um só, para todos)</label>
            <textarea
              id="tpl-html"
              {...FIELDS.updateSettings.adTemplateHtml}
              value={html}
              onChange={(e) => {
                setHtml(e.target.value);
                setSaveResult(null);
              }}
              rows={16}
              spellCheck={false}
              className={`${inputClass} mt-1 font-mono text-xs leading-relaxed`}
            />
            <p className="mt-1.5 text-xs leading-relaxed text-[var(--dim)]">
              Onde está <code className="font-mono font-bold">{"{{descricao}}"}</code> entra
              o texto de cada anúncio — essa é a parte por item. Todo o
              resto é geral e vale para todos: tabela de frete, envio,
              garantia, pagamento, devoluções e o aviso de peças usadas vão
              escritos aqui dentro, do seu jeito. Este HTML é um mock: hoje
              ele não é enviado a lugar nenhum, e quem vai juntar tudo no
              sistema real é a IA do backend.
            </p>
          </div>

          <div>
            <p className={labelClass}>Pré-visualização com um anúncio de exemplo</p>
            <div className="mt-1.5">
              <AdHtmlPreview html={previewHtml} />
            </div>
          </div>

          <div className="flex items-center gap-3">
            <button
              type="button"
              disabled={mutation.isPending}
              onClick={() => mutation.mutate({ adTemplateHtml: html })}
              className="rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 font-bold text-[var(--accent-ink)] disabled:opacity-60"
            >
              {mutation.isPending ? "Salvando…" : "Salvar HTML"}
            </button>
          </div>
        </div>
      ) : null}
      {mutation.error ? (
        <p className="mt-2 text-sm text-red-600">
          Não foi possível salvar. Tente de novo.
        </p>
      ) : null}
    </div>
  );
}
