import { useState, type FormEvent } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { api } from "../../api/client";
import { FIELDS } from "../../lib/app-helpers";

// Function limits of the cadastro flow — how many photos one ad may
// carry, and the vision-AI confidence below which a second opinion runs
// before anything is filled. Two hands touch them, each with its own
// rule: the PLATFORM ADMIN sets the photo ceiling for the conta (2 to
// 50) — mode "admin" — and the store's super user of control configures
// the conta's photo limit DOWN from that ceiling, plus the AI index,
// each field only while he holds its release (edit_photo_limit /
// edit_ai_threshold) — mode "conta". The cadastro wizard reads the
// configured values.
export function LimitesSettings(props: {
  // The store these limits belong to — they are per store and are saved
  // on that store's own row.
  storeId: string;
  photoLimit: number;
  // The admin's ceiling for this store's photo count (2–50).
  photoLimitMax: number;
  aiThreshold: number;
  mode: "admin" | "conta";
  // Conta mode only: the super user's releases for each field.
  canEditPhotos?: boolean;
  canEditAi?: boolean;
  // Overrides the opening explanation. "" keeps the default text.
  intro: string;
}) {
  const queryClient = useQueryClient();
  const [photoLimit, setPhotoLimit] = useState(String(props.photoLimit));
  const [photoMax, setPhotoMax] = useState(String(props.photoLimitMax));
  const [aiPercent, setAiPercent] = useState(
    String(Math.round(props.aiThreshold * 100)),
  );
  const [saved, setSaved] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const isAdminMode = props.mode === "admin";
  const photosEditable = isAdminMode || (props.canEditPhotos ?? false);
  const aiEditable = isAdminMode || (props.canEditAi ?? false);
  const nothingEditable = !photosEditable && !aiEditable;

  const mutation = useMutation({
    mutationFn: async (vars: {
      photoLimitPerAd?: number;
      photoLimitMax?: number;
      aiConfidenceThreshold?: number;
    }) => await api.updateSettings({ ...vars, storeId: props.storeId }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ["settings"] });
      setSaved(true);
      setError(null);
    },
    onError: (e) =>
      setError(
        e instanceof Error
          ? e.message
          : "Não foi possível salvar os limites. Tente de novo.",
      ),
  });

  function handleSave(event: FormEvent) {
    event.preventDefault();
    const percent = Number(aiPercent);
    if (aiEditable && (!Number.isFinite(percent) || percent < 50 || percent > 95)) {
      setError("O acerto mínimo da IA precisa ficar entre 50% e 95%.");
      return;
    }
    if (isAdminMode) {
      const max = Number(photoMax);
      if (!Number.isInteger(max) || max < 2 || max > 50) {
        setError(
          "O máximo de fotos por anúncio precisa ser um número de 2 a 50 — é o admin da ferramenta quem define esse teto.",
        );
        return;
      }
      setSaved(false);
      setError(null);
      mutation.mutate({
        photoLimitMax: max,
        aiConfidenceThreshold: percent / 100,
      });
      return;
    }
    const vars: {
      photoLimitPerAd?: number;
      aiConfidenceThreshold?: number;
    } = {};
    if (photosEditable) {
      const photos = Number(photoLimit);
      if (
        !Number.isInteger(photos) ||
        photos < 2 ||
        photos > props.photoLimitMax
      ) {
        setError(
          `O limite de fotos por anúncio precisa ser um número de 2 a ${props.photoLimitMax} — o máximo que o admin da ferramenta liberou para esta conta. Você pode configurar para menos, nunca para mais.`,
        );
        return;
      }
      vars.photoLimitPerAd = photos;
    }
    if (aiEditable) vars.aiConfidenceThreshold = percent / 100;
    setSaved(false);
    setError(null);
    mutation.mutate(vars);
  }

  const inputClass =
    "w-full rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 py-2.5 text-sm disabled:opacity-60";
  const labelClass =
    "block text-xs font-bold tracking-wide uppercase text-[var(--dim)]";

  return (
    <form onSubmit={handleSave} aria-label="Limites das funções">
      <p className="text-sm leading-relaxed text-[var(--dim)]">
        {props.intro ||
          (isAdminMode
            ? "Limites desta conta que você, admin da ferramenta, define: o teto de fotos por anúncio (de 2 a 50) e o acerto mínimo da IA. O super usuário da conta só mexe nesses valores se tiver a liberação de cada um — e nas fotos ele só pode baixar do teto, nunca passar dele."
            : "Limites que valem para as funções do cadastro nesta conta. Nas fotos, o admin da ferramenta define o teto e você pode configurar para menos; no índice da IA, você mexe se tiver a liberação. Liberar uma função para alguém só vale enquanto você também tiver essa função: se você perder uma função, as liberações que você fez dela caem junto.")}
      </p>
      <div className="mt-4 grid grid-cols-1 gap-3.5 sm:grid-cols-2">
        {isAdminMode ? (
          <div>
            <label htmlFor="photo-limit-max" className={labelClass}>
              Máximo de fotos por anúncio (teto)
            </label>
            <input
              id="photo-limit-max"
              {...FIELDS.updateSettings.photoLimitMax}
              value={photoMax}
              onChange={(e) => setPhotoMax(e.target.value)}
              inputMode="numeric"
              className={`${inputClass} mt-1`}
            />
            <p className="mt-1 text-xs leading-relaxed text-[var(--dim)]">
              De 2 a 50 — quem define é você, admin. Hoje esta conta está
              configurada para até {props.photoLimit}{" "}
              {props.photoLimit === 1 ? "foto" : "fotos"} por anúncio: se
              o teto novo ficar abaixo disso, o limite da conta baixa
              junto. O super usuário pode configurar para menos que o
              teto, se tiver a liberação de mexer na quantidade de fotos.
            </p>
          </div>
        ) : (
          <div>
            <label htmlFor="photo-limit" className={labelClass}>
              Fotos por anúncio (máximo)
            </label>
            <input
              id="photo-limit"
              {...FIELDS.updateSettings.photoLimitPerAd}
              value={photoLimit}
              onChange={(e) => setPhotoLimit(e.target.value)}
              inputMode="numeric"
              disabled={!photosEditable}
              className={`${inputClass} mt-1`}
            />
            <p className="mt-1 text-xs leading-relaxed text-[var(--dim)]">
              {photosEditable
                ? `O admin da ferramenta liberou até ${props.photoLimitMax} fotos para esta conta — você pode configurar o limite de 2 até esse teto, sempre para menos que ele. A pesquisa por imagem continua usando até 6.`
                : "Você ainda não tem a liberação de mexer na quantidade de fotos — quem libera é o admin da ferramenta. Hoje o limite desta conta é de " +
                  `${props.photoLimit} fotos por anúncio (teto de ${props.photoLimitMax} definido pelo admin).`}
            </p>
          </div>
        )}
        <div>
          <label htmlFor="ai-threshold" className={labelClass}>
            Acerto mínimo da IA (%)
          </label>
          <input
            id="ai-threshold"
            type="number"
            min={50}
            max={95}
            step={1}
            value={aiPercent}
            onChange={(e) => setAiPercent(e.target.value)}
            inputMode="numeric"
            disabled={!aiEditable}
            className={`${inputClass} mt-1`}
          />
          <p className="mt-1 text-xs leading-relaxed text-[var(--dim)]">
            {aiEditable
              ? "Confiança mínima para a IA preencher direto (de 50% a 95%). Abaixo disso, o sistema roda a segunda opinião antes de preencher qualquer coisa."
              : "Você ainda não tem a liberação de mexer no índice de acerto da IA — quem libera é o admin da ferramenta. Abaixo desse acerto, o sistema roda a segunda opinião antes de preencher qualquer coisa."}
          </p>
        </div>
      </div>
      {error ? (
        <p className="mt-3 text-sm text-[var(--danger)]" role="alert">
          {error}
        </p>
      ) : null}
      {saved && !error ? (
        <p className="mt-3 text-sm font-semibold text-[var(--success)]">
          Limites salvos — já valem no cadastro.
        </p>
      ) : null}
      <button
        type="submit"
        disabled={mutation.isPending || nothingEditable}
        className="mt-4 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 font-bold text-[var(--accent-ink)] disabled:opacity-60"
      >
        {mutation.isPending ? "Salvando…" : "Salvar limites"}
      </button>
      {nothingEditable ? (
        <p className="mt-2 text-xs leading-relaxed text-[var(--dim)]">
          Sem a liberação do admin da ferramenta, estes limites ficam só
          para consulta.
        </p>
      ) : null}
    </form>
  );
}
