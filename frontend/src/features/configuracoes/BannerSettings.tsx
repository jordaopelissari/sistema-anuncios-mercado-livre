import { useRef, useState, type ChangeEvent, type FormEvent } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { ImagePlus, RotateCcw, Upload } from "lucide-react";
import { fileToBase64 } from "@hatch/space-sdk/client";
import { api } from "../../api/client";
import logoUniao from "../../assets-base64/logo-uniao";
import { BANNER_THEMES, DEFAULT_BANNER, FIELDS, LOGO_CLASS, LOGO_SIZE_PX, bannerLogoSrc, bannerThemeMeta, type Banner, type BannerLogo, type BannerTheme } from "../../lib/app-helpers";

export function BannerSettings(props: { banner: Banner; realMode: boolean }) {
  const queryClient = useQueryClient();
  const [storeName, setStoreName] = useState(props.banner.store_name);
  const [tagline, setTagline] = useState(props.banner.tagline);
  const [theme, setTheme] = useState<BannerTheme>(props.banner.theme);
  const [logo, setLogo] = useState<BannerLogo>(props.banner.logo);
  const customUrl = props.banner.custom_logo_url;
  const [previewUrl, setPreviewUrl] = useState<string | null>(null);
  const [nameError, setNameError] = useState<string | null>(null);
  const [saveError, setSaveError] = useState<string | null>(null);
  const [uploadError, setUploadError] = useState<string | null>(null);
  const [savedNote, setSavedNote] = useState(false);
  const fileRef = useRef<HTMLInputElement>(null);

  const invalidateBanner = () =>
    queryClient.invalidateQueries({ queryKey: ["banner"] });

  const uploadMutation = useMutation({
    mutationFn: async (file: File) => {
      const { dataBase64, mimeType } = await fileToBase64(file);
      return await api.uploadBannerLogo({ storeId: props.banner.store_id, dataBase64, mimeType });
    },
    onSuccess: () => {
      setLogo("personalizado");
      invalidateBanner();
    },
    onError: (error) =>
      setUploadError(
        error instanceof Error
          ? error.message
          : "Não foi possível enviar o logo. Tente uma imagem JPG ou PNG menor.",
      ),
  });

  const saveMutation = useMutation({
    mutationFn: async () =>
      await api.updateBanner({
        storeId: props.banner.store_id,
        storeName: storeName.trim(),
        tagline: tagline.trim(),
        theme,
        logo,
      }),
    onSuccess: () => {
      setSavedNote(true);
      invalidateBanner();
    },
    onError: () =>
      setSaveError("Não foi possível salvar o banner. Confira os campos e tente de novo."),
  });

  function handleFile(event: ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0];
    event.target.value = "";
    if (!file) return;
    setUploadError(null);
    setPreviewUrl(URL.createObjectURL(file));
    uploadMutation.mutate(file);
  }

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    if (!storeName.trim()) {
      setNameError("Dê um nome à loja no banner.");
      return;
    }
    setNameError(null);
    setSaveError(null);
    setSavedNote(false);
    saveMutation.mutate();
  }

  function restoreExample() {
    setStoreName(DEFAULT_BANNER.store_name);
    setTagline(DEFAULT_BANNER.tagline);
    setTheme(DEFAULT_BANNER.theme);
    setLogo("exemplo");
    setPreviewUrl(null);
    setSavedNote(false);
  }

  const previewBanner: Banner = {
    store_id: props.banner.store_id,
    store_name: storeName || DEFAULT_BANNER.store_name,
    tagline,
    theme,
    logo,
    custom_logo_url: previewUrl ?? customUrl,
  };
  const previewSrc =
    logo === "personalizado" && previewUrl
      ? previewUrl
      : bannerLogoSrc(previewBanner);

  const inputClass =
    "w-full rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm";
  const labelClass =
    "block text-xs font-bold tracking-wide uppercase text-[var(--dim)]";

  const logoOptions: Array<{ key: BannerLogo; label: string }> = [
    { key: "exemplo", label: "Logo padrão" },
    { key: "personalizado", label: "Meu logo" },
    { key: "sem-logo", label: "Sem logo" },
  ];

  return (
    <form onSubmit={handleSubmit} aria-label="Configurações do banner da loja">
      <p className="text-sm text-[var(--dim)]">
        O banner fica pequeno no topo do painel e rola junto com a página.
        Troque o nome, a frase, a cor e o logo quando quiser. O logo tem
        tamanho padrão fixo de {LOGO_SIZE_PX} × {LOGO_SIZE_PX} px no banner,
        em qualquer tela.
      </p>

        {/* Live preview, same size and alignment as the real banner. */}
        <div
          className={`mt-4 flex items-center gap-3 rounded-xl border px-3 py-2.5 ${bannerThemeMeta(theme).barClass}`}
          aria-label="Pré-visualização do banner"
        >
          {previewSrc ? (
            <img
              src={previewSrc}
              alt="Pré-visualização do logo"
              width={LOGO_SIZE_PX}
              height={LOGO_SIZE_PX}
              className={LOGO_CLASS}
            />
          ) : null}
          <div className="min-w-0 flex-1">
            <p className="text-[13px] leading-tight font-extrabold tracking-tight uppercase min-[480px]:text-[15px] [display:-webkit-box] [-webkit-box-orient:vertical] [-webkit-line-clamp:2] overflow-hidden">
              {previewBanner.store_name}
            </p>
            <p className="mt-0.5 truncate text-xs opacity-70">
              {tagline || " "}
            </p>
          </div>
        </div>

        <div className="mt-4 flex flex-col gap-3.5">
          <div>
            <label htmlFor="banner-name" className={labelClass}>
              Nome da loja *
            </label>
            <input
              id="banner-name"
              {...FIELDS.updateBanner.storeName}
              value={storeName}
              onChange={(e) => setStoreName(e.target.value)}
              placeholder="União Auto Peças"
              className={`${inputClass} mt-1`}
            />
            {nameError ? (
              <p className="mt-1 text-sm text-red-600">{nameError}</p>
            ) : null}
          </div>

          <div>
            <label htmlFor="banner-tagline" className={labelClass}>
              Frase do banner
            </label>
            <input
              id="banner-tagline"
              {...FIELDS.updateBanner.tagline}
              value={tagline}
              onChange={(e) => setTagline(e.target.value)}
              placeholder="Painel de anúncios · Mercado Livre"
              className={`${inputClass} mt-1`}
            />
          </div>

          <div>
            <span className={labelClass}>Cor do banner</span>
            <div className="mt-1.5 flex gap-2" role="group" aria-label="Cor do banner">
              {BANNER_THEMES.map((t) => (
                <button
                  key={t.key}
                  type="button"
                  onClick={() => setTheme(t.key)}
                  aria-pressed={theme === t.key}
                  className={`flex flex-1 items-center justify-center gap-2 rounded-lg border px-3 py-2 text-sm font-semibold ${
                    theme === t.key
                      ? "border-[var(--text)] bg-[var(--bg)]"
                      : "border-[var(--border)]"
                  }`}
                >
                  <span
                    className={`h-4 w-4 shrink-0 rounded-full border border-black/20 ${t.swatchClass}`}
                    aria-hidden
                  />
                  {t.label}
                </button>
              ))}
            </div>
          </div>

          <div>
            <span className={labelClass}>Logo</span>
            <div className="mt-1.5 flex gap-2" role="group" aria-label="Escolher logo do banner">
              {logoOptions.map((option) => (
                <button
                  key={option.key}
                  type="button"
                  onClick={() => setLogo(option.key)}
                  aria-pressed={logo === option.key}
                  className={`flex-1 rounded-lg border px-2 py-2 text-sm font-semibold ${
                    logo === option.key
                      ? "border-[var(--text)] bg-[var(--bg)]"
                      : "border-[var(--border)]"
                  }`}
                >
                  {option.label}
                </button>
              ))}
            </div>

            {logo === "exemplo" ? (
              <div className="mt-2 flex items-center gap-3 rounded-lg border border-[var(--border)] p-2.5">
                <img
                  src={logoUniao}
                  alt="Logo padrão da União Auto Peças"
                  width={LOGO_SIZE_PX}
                  height={LOGO_SIZE_PX}
                  className={LOGO_CLASS}
                />
                <p className="text-xs text-[var(--dim)]">
                  Logo novo da loja, criado para este app: escudo preto com
                  o carro branco e a engrenagem vermelha. Ele aparece ao
                  lado do nome da loja sempre no tamanho padrão de{" "}
                  {LOGO_SIZE_PX} × {LOGO_SIZE_PX} px — e você pode trocar
                  pelo seu logo aqui do lado.
                </p>
              </div>
            ) : null}

            {logo === "personalizado" ? (
              <div className="mt-2 rounded-lg border border-[var(--border)] p-2.5">
                <div className="flex items-center gap-3">
                  {previewUrl ?? customUrl ? (
                    <img
                      src={(previewUrl ?? customUrl)!}
                      alt="Seu logo enviado"
                      width={LOGO_SIZE_PX}
                      height={LOGO_SIZE_PX}
                      className={LOGO_CLASS}
                    />
                  ) : (
                    <div
                      className="flex h-12 w-12 shrink-0 items-center justify-center rounded-lg bg-[var(--bg)] text-[var(--dim)]"
                      aria-hidden
                    >
                      <ImagePlus size={18} />
                    </div>
                  )}
                  <p className="flex-1 text-xs text-[var(--dim)]">
                    {customUrl || previewUrl
                      ? "Logo seu já está no banner. Envie outro arquivo para substituir."
                      : `Envie o logo da sua loja (JPG, PNG ou WebP, até 3 MB). Ele entra no mesmo tamanho padrão fixo de ${LOGO_SIZE_PX} × ${LOGO_SIZE_PX} px do logo padrão.`}
                  </p>
                </div>
                {props.realMode ? (
                  <p className="mt-2.5 text-xs leading-relaxed text-[var(--dim)]">
                    No modo real (mock desligado), o front não envia
                    arquivos: quem manda o logo é o backend, e ele fica em
                    cache na sessão do navegador — a troca do logo, nesse
                    modo, é feita no backend. No mock, o envio abaixo
                    continua como está hoje.
                  </p>
                ) : (
                  <>
                    <input
                      ref={fileRef}
                      type="file"
                      accept="image/jpeg,image/png,image/webp"
                      onChange={handleFile}
                      className="sr-only"
                      aria-label="Enviar meu logo"
                    />
                    <button
                      type="button"
                      onClick={() => fileRef.current?.click()}
                      disabled={uploadMutation.isPending}
                      className="mt-2.5 flex w-full items-center justify-center gap-2 rounded-[var(--radius)] border border-[var(--border)] px-4 py-2.5 text-sm font-bold disabled:opacity-60"
                    >
                      <Upload size={16} aria-hidden />
                      {uploadMutation.isPending
                        ? "Enviando…"
                        : customUrl || previewUrl
                          ? "Enviar outro logo"
                          : "Enviar meu logo"}
                    </button>
                    {uploadError ? (
                      <p className="mt-2 text-sm text-red-600">{uploadError}</p>
                    ) : null}
                  </>
                )}
              </div>
            ) : null}
          </div>

          {saveError ? (
            <p className="text-sm text-red-600">{saveError}</p>
          ) : null}
          {savedNote ? (
            <p className="text-sm font-semibold text-emerald-600 dark:text-emerald-400">
              Banner salvo.
            </p>
          ) : null}

          <div className="flex flex-wrap gap-2 pt-1">
            <button
              type="button"
              onClick={restoreExample}
              className="flex items-center gap-1.5 rounded-[var(--radius)] border border-[var(--border)] px-3 py-2.5 text-sm font-semibold"
            >
              <RotateCcw size={15} aria-hidden />
              Voltar ao padrão
            </button>
            <button
              type="submit"
              disabled={saveMutation.isPending || uploadMutation.isPending}
              className="flex-1 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 font-bold text-[var(--accent-ink)] disabled:opacity-60"
            >
              {saveMutation.isPending ? "Salvando…" : "Salvar banner"}
            </button>
          </div>
      </div>
    </form>
  );
}
