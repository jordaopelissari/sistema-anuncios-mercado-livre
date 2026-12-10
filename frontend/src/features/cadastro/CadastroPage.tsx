import { useEffect, useMemo, useRef, useState } from "react";
import { useMutation } from "@tanstack/react-query";
import { AlertTriangle, ArrowLeft, ArrowRight, BadgeCheck, Barcode, Camera, Check, ExternalLink, FileCode2, Hash, Images, ListChecks, Loader2, Lock, LogOut, PackageCheck, ScanSearch, Search, Sparkles, TrendingUp, X } from "lucide-react";
import { api } from "../../api/client";
import { brl, type Ad, type Stage } from "../../components/shared";
import { AdHtmlPreview } from "../anuncios/AdHtmlPreview";
import { parsePriceInput } from "../anuncios/ad-helpers";
import { FIELDS, buildAdHtml, suggestedAdText, type AdTemplate, type Page, type StartField } from "../../lib/app-helpers";
import { PHOTOS } from "../../lib/photos";

export function CadastroPage(props: {
  ad: Ad | null;
  storeId: string;
  photoLimit: number;
  aiThreshold: number;
  startField: StartField;
  adTemplate: AdTemplate;
  canPublish: boolean;
  onBack: () => void;
  onLogout: () => void;
  onSaved: () => void;
}) {
  const editing = props.ad;

  // ----- Wizard state -------------------------------------------------------
  const [step, setStep] = useState(1);

  // Etapa 1 — Fotos. Staged photos live only in this page (client-side
  // previews via object URLs, or the bundled example photos). Nothing is
  // uploaded or persisted yet — this is the visual mock of the flow.
  type StagedPhoto = { id: string; src: string; label: string; exampleKey: string | null };
  const [staged, setStaged] = useState<StagedPhoto[]>(() =>
    editing?.photo_key && PHOTOS[editing.photo_key]
      ? [
          {
            id: "existente",
            src: PHOTOS[editing.photo_key]!.src,
            label: PHOTOS[editing.photo_key]!.label,
            exampleKey: editing.photo_key,
          },
        ]
      : [],
  );
  const cameraRef = useRef<HTMLInputElement>(null);
  const galleryRef = useRef<HTMLInputElement>(null);

  // Etapa 2 — Identificação (preenchida pelo mock de "Puxar informações").
  const [identified, setIdentified] = useState(false);
  const [identifying, setIdentifying] = useState(false);
  const [peca, setPeca] = useState("");
  const [veiculo, setVeiculo] = useState("");
  const [anos, setAnos] = useState("");
  const [lado, setLado] = useState("Esquerdo");
  const [condicao, setCondicao] = useState("Usado");
  const [detalhes, setDetalhes] = useState("");
  const [title, setTitle] = useState(editing?.title ?? "");

  // Etapa 3 — Preço.
  const [priceSearched, setPriceSearched] = useState(false);
  const [finalPrice, setFinalPrice] = useState(
    editing?.price != null ? String(editing.price).replace(".", ",") : "",
  );

  // Etapa 4 — Nº da peça + campos clássicos do cadastro.
  const [partNumber, setPartNumber] = useState(editing?.part_number ?? "");
  const [oem, setOem] = useState(editing?.oem_code ?? "");
  const [partConfirmed, setPartConfirmed] = useState(false);
  const [sku, setSku] = useState(editing?.sku ?? "");
  const [barcode, setBarcode] = useState(editing?.barcode ?? "");
  const [stock, setStock] = useState(
    editing?.stock != null ? String(editing.stock) : "",
  );
  const [notes, setNotes] = useState(editing?.notes ?? "");

  // Etapa 6 — MLB gerado no mock ao confirmar a publicação.
  const [mlb, setMlb] = useState<string | null>(editing?.ml_id ?? null);
  const [saveError, setSaveError] = useState<string | null>(null);

  const barcodeRef = useRef<HTMLInputElement>(null);
  const skuRef = useRef<HTMLInputElement>(null);

  // ----- Mock data (demonstração) ------------------------------------------
  // Identification and price research are simulated with example data so the
  // flow can be seen end to end; nothing here is a real lookup.
  const MOCK_ID = {
    peca: "Farol principal com máscara negra",
    veiculo: "Fiat Uno",
    anos: "2011 a 2016",
    lado: "Esquerdo",
    condicao: "Usado",
    detalhes:
      "Com lâmpada · lente com desgaste leve · botão de pisca-alerta visível na foto da embalagem",
    confidence: 0.87,
    ocr: ["51866513", "FIAT · 12V", "E1 045", "Lado E"],
    partNumber: "51866513",
    oem: "OEM Fiat 51866513",
  };

  const COMPARABLES = [
    { title: "Farol Uno Vivace 2011 A 2016 Máscara Negra Lado Esquerdo", price: 289.9 },
    { title: "Farol Fiat Uno 2012 2013 2014 Máscara Negra LE Usado", price: 319.9 },
    { title: "Farol Uno Way 2011/2016 Máscara Negra Esquerdo Original", price: 349.0 },
    { title: "Farol Fiat Uno Vivace Máscara Negra Lado Esquerdo", price: 365.5 },
    { title: "Farol Uno 2015 Máscara Negra LE Com Lâmpada", price: 399.9 },
  ];

  const priceStats = useMemo(() => {
    const sorted = [...COMPARABLES].map((c) => c.price).sort((a, b) => a - b);
    const mid = sorted[Math.floor(sorted.length / 2)] ?? 0;
    return {
      median: mid,
      min: sorted[0] ?? 0,
      max: sorted[sorted.length - 1] ?? 0,
      count: sorted.length,
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const finalPriceValue = parsePriceInput(finalPrice);
  const premiumFee =
    finalPriceValue != null ? finalPriceValue * 0.17 : null;
  const priceStatus = useMemo(() => {
    if (finalPriceValue == null || !priceSearched) return null;
    const ratio = finalPriceValue / priceStats.median;
    if (ratio >= 0.9 && ratio <= 1.1)
      return { label: "Preço de acordo com a mediana do Mercado Livre", tone: "ok" as const };
    if (ratio > 1.1)
      return { label: "Preço acima da mediana — confira os comparáveis", tone: "warn" as const };
    return { label: "Preço abaixo da mediana — pode vender mais rápido", tone: "warn" as const };
  }, [finalPriceValue, priceSearched, priceStats.median]);

  const baseDescription = useMemo(() => {
    const lines = [
      title || "Anúncio sem título",
      "",
      `Veículo: ${veiculo || "—"} ${anos}`,
      `Lado: ${lado} · Condição: ${condicao}`,
      detalhes ? `Detalhes: ${detalhes}` : "",
      partNumber ? `Nº da peça: ${partNumber}` : "",
      "",
      "Vendedor Allef",
    ];
    return lines.filter((l) => l !== "").join("\n") + (title ? "" : "");
  }, [title, veiculo, anos, lado, condicao, detalhes, partNumber]);

  // Etapa 5 — the ad text that goes in the middle of the HTML identity.
  // Seeded from the plain description when the review opens; the "Gerar
  // texto" mock can replace it with a richer generated version, and it
  // stays editable either way.
  const [adText, setAdText] = useState("");
  const [generatingText, setGeneratingText] = useState(false);
  const adTextSeededRef = useRef(false);
  useEffect(() => {
    if (step === 5 && !adTextSeededRef.current) {
      adTextSeededRef.current = true;
      setAdText((prev) => (prev ? prev : baseDescription));
    }
  }, [step, baseDescription]);

  function handleGenerateText() {
    setGeneratingText(true);
    window.setTimeout(() => {
      setGeneratingText(false);
      setAdText(
        suggestedAdText({
          title,
          veiculo,
          anos,
          lado,
          condicao,
          detalhes,
          partNumber,
          oem,
        }),
      );
    }, 900);
  }

  // Final description: the ad's own text only. When the advanced use is
  // on, the single HTML model wraps it at the {{descricao}} placeholder —
  // nothing else is appended to the text.
  const finalDescription = adText || baseDescription;
  const adHtml = props.adTemplate.enabled
    ? buildAdHtml(props.adTemplate, finalDescription)
    : null;

  // ----- Etapa 1 helpers -----------------------------------------------------
  function addFiles(files: FileList | null) {
    if (!files) return;
    const room = 50 - staged.length;
    const picked = Array.from(files).slice(0, Math.max(room, 0));
    const next: StagedPhoto[] = picked.map((file, i) => ({
      id: `file-${Date.now()}-${i}`,
      src: URL.createObjectURL(file),
      label: file.name,
      exampleKey: null,
    }));
    setStaged((prev) => [...prev, ...next]);
  }

  function addExamplePhoto(key: string) {
    const photo = PHOTOS[key];
    if (!photo || staged.length >= 50) return;
    setStaged((prev) => [
      ...prev,
      { id: `ex-${key}-${prev.length}`, src: photo.src, label: photo.label, exampleKey: key },
    ]);
  }

  function removeStaged(id: string) {
    setStaged((prev) => prev.filter((p) => p.id !== id));
  }

  // ----- Etapa 2 mock --------------------------------------------------------
  function handleIdentify() {
    setIdentifying(true);
    window.setTimeout(() => {
      setIdentifying(false);
      setIdentified(true);
      setPriceSearched(true);
      setPeca(MOCK_ID.peca);
      setVeiculo(MOCK_ID.veiculo);
      setAnos(MOCK_ID.anos);
      setLado(MOCK_ID.lado);
      setCondicao(MOCK_ID.condicao);
      setDetalhes(MOCK_ID.detalhes);
      setTitle(
        `${MOCK_ID.peca} ${MOCK_ID.veiculo} ${MOCK_ID.anos} ${MOCK_ID.lado}`,
      );
      setPartNumber(MOCK_ID.partNumber);
      setOem(MOCK_ID.oem);
      setPartConfirmed(true);
      if (!finalPrice) {
        setFinalPrice(String(priceStats.median).replace(".", ","));
      }
    }, 1400);
  }

  // ----- Save (confirmar na revisão → Publicado) ------------------------------
  const saveMutation = useMutation({
    mutationFn: async (mlbValue: string) => {
      const firstExample = staged.find((p) => p.exampleKey)?.exampleKey ?? null;
      const payload = {
        title: title.trim(),
        photoKey: firstExample ?? editing?.photo_key ?? null,
        price: finalPriceValue,
        stock: stock.trim() === "" ? null : Number(stock),
        sku: sku.trim() === "" ? null : sku.trim(),
        barcode: barcode.trim() === "" ? null : barcode.trim(),
        partNumber: partNumber.trim() === "" ? null : partNumber.trim(),
        oemCode: oem.trim() === "" ? null : oem.trim(),
        mlId: mlbValue,
        stage: "publicado" as Stage,
        notes: notes.trim() === "" ? null : notes.trim(),
      };
      return editing
        ? await api.updateAd({ id: editing.id, ...payload })
        : await api.createAd({ storeId: props.storeId, ...payload });
    },
    onSuccess: () => setStep(6),
    onError: () =>
      setSaveError("Não foi possível salvar o anúncio. Confira os campos e tente de novo."),
  });

  function handleConfirmPublish() {
    if (!title.trim()) {
      setSaveError("Dê um título ao anúncio antes de publicar (Etapa 2).");
      return;
    }
    setSaveError(null);
    const mlbValue =
      mlb ?? `MLB${Math.floor(1000000000 + Math.random() * 8999999999)}`;
    setMlb(mlbValue);
    saveMutation.mutate(mlbValue);
  }

  const inputClass =
    "w-full rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm";
  const labelClass = "block text-xs font-bold tracking-wide uppercase text-[var(--dim)]";

  const FLOW_STEPS = [
    { n: 1, label: "Fotos", icon: Camera },
    { n: 2, label: "Identificação", icon: ScanSearch },
    { n: 3, label: "Preço", icon: TrendingUp },
    { n: 4, label: "Nº da peça", icon: Hash },
    { n: 5, label: "Revisão", icon: ListChecks },
    { n: 6, label: "Publicado", icon: PackageCheck },
  ];
  const currentStepMeta = FLOW_STEPS[step - 1] ?? FLOW_STEPS[0]!;

  return (
    <>
      {/* Page top bar — part of the normal flow, it scrolls with the page. */}
      <div className="bg-[var(--header-bg)] text-[var(--header-text)]">
        <div className="mx-auto w-full max-w-5xl px-4 pt-safe pb-5">
          <div className="mt-4 flex items-center gap-3">
            <button
              type="button"
              onClick={props.onBack}
              aria-label="Voltar à página inicial do painel"
              className="group flex shrink-0 items-center gap-1.5 rounded-full border border-white/25 px-3 py-2 text-sm font-bold"
            >
              <ArrowLeft
                size={16}
                aria-hidden
                className="transition-transform duration-200 group-hover:-translate-x-1"
              />
              Voltar
            </button>
            <div className="min-w-0 flex-1">
              <h1 className="truncate text-lg leading-tight font-extrabold">
                {editing ? "Editar anúncio" : "Novo anúncio"}
              </h1>
              <p className="truncate text-xs opacity-70">
                Da foto ao publicado em 6 etapas — demonstração visual do fluxo.
              </p>
            </div>
            <button
              type="button"
              onClick={props.onLogout}
              aria-label="Sair da área do admin"
              className="flex shrink-0 items-center gap-1.5 rounded-full border border-white/25 px-3 py-2 text-sm font-bold"
            >
              <LogOut size={16} aria-hidden />
              Sair
            </button>
          </div>

          {/* Stepper progress — segments + current step name (mobile-safe). */}
          <div className="mt-5" aria-label={`Etapa ${step} de 6: ${currentStepMeta.label}`}>
            <div className="flex gap-1.5" aria-hidden>
              {FLOW_STEPS.map((s) => (
                <span
                  key={s.n}
                  className={`h-1.5 flex-1 rounded-full ${
                    s.n <= step ? "bg-[var(--accent)]" : "bg-white/25"
                  }`}
                />
              ))}
            </div>
            <ol className="mt-2.5 flex flex-wrap gap-x-3 gap-y-1">
              {FLOW_STEPS.map((s) => {
                const StepIcon = s.icon;
                const state =
                  s.n === step ? "atual" : s.n < step ? "feita" : "pendente";
                return (
                  <li key={s.n}>
                    <button
                      type="button"
                      onClick={() => setStep(s.n)}
                      aria-current={s.n === step ? "step" : undefined}
                      className={`flex items-center gap-1 text-xs font-bold ${
                        state === "atual"
                          ? "text-[var(--accent)]"
                          : state === "feita"
                            ? "opacity-90"
                            : "opacity-50"
                      }`}
                    >
                      <StepIcon size={13} aria-hidden />
                      {s.n}. {s.label}
                    </button>
                  </li>
                );
              })}
            </ol>
          </div>
        </div>
      </div>

      <main className="mx-auto w-full max-w-5xl px-4 pt-5 pb-10">
        <div className="mx-auto w-full max-w-2xl rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-5">
          {/* ================= ETAPA 1 — FOTOS ================= */}
          {step === 1 ? (
            <section aria-label="Etapa 1: Fotos">
              <h2 className="flex items-center gap-2 text-base font-extrabold">
                <Camera size={19} aria-hidden />
                Etapa 1 — Fotos da peça
              </h2>
              <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
                Envie as fotos de duas formas: tirando na hora ou escolhendo
                da galeria. A primeira foto vira a <strong>capa</strong> do
                anúncio. Dá para tirar uma foto da seleção se escolheu errado
                — depois de salvo, a foto <strong>não tem botão de excluir</strong>.
              </p>

              <input
                ref={cameraRef}
                type="file"
                accept="image/*"
                capture="environment"
                multiple
                className="sr-only"
                aria-label="Tirar foto com a câmera"
                onChange={(e) => {
                  addFiles(e.target.files);
                  e.target.value = "";
                }}
              />
              <input
                ref={galleryRef}
                type="file"
                accept="image/*"
                multiple
                className="sr-only"
                aria-label="Escolher fotos da galeria"
                onChange={(e) => {
                  addFiles(e.target.files);
                  e.target.value = "";
                }}
              />
              <div className="mt-4 grid grid-cols-2 gap-2">
                <button
                  type="button"
                  onClick={() => cameraRef.current?.click()}
                  className="flex items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-3.5 text-base font-bold text-[var(--accent-ink)]"
                >
                  <Camera size={20} aria-hidden />
                  Tirar foto
                </button>
                <button
                  type="button"
                  onClick={() => galleryRef.current?.click()}
                  className="flex items-center justify-center gap-2 rounded-[var(--radius)] border border-[var(--border)] px-4 py-3.5 text-base font-bold"
                >
                  <Images size={20} aria-hidden />
                  Escolher da galeria
                </button>
              </div>
              <p className="mt-2 text-xs text-[var(--dim)]">
                No celular, “Tirar foto” abre direto a câmera traseira; no
                computador, abre o seletor de arquivos. Até 6 fotos entram na
                pesquisa por imagem e até {props.photoLimit} fotos por anúncio
                (limite definido nas Configurações).
              </p>

              <div className="mt-4 flex items-center justify-between gap-2 rounded-lg bg-[var(--bg)] px-3 py-2.5">
                <p className="text-sm font-bold">
                  Nº de fotos do Allef: {staged.length}
                </p>
                <p className="text-xs text-[var(--dim)]">
                  {staged.length === 0
                    ? "nenhuma foto ainda"
                    : staged.length === 1
                      ? "a foto é a capa"
                      : "a 1ª é a capa do anúncio"}
                </p>
              </div>

              {staged.length > 0 ? (
                <ul className="mt-3 grid grid-cols-3 gap-2" aria-label="Fotos escolhidas">
                  {staged.map((photo, i) => (
                    <li key={photo.id} className="relative">
                      <img
                        src={photo.src}
                        alt={`Foto ${i + 1}: ${photo.label}`}
                        className="aspect-square w-full rounded-lg border border-[var(--border)] bg-white object-contain"
                      />
                      {i === 0 ? (
                        <span className="absolute top-1.5 left-1.5 rounded-full bg-[var(--text)] px-2 py-0.5 text-[11px] font-bold text-[var(--bg)]">
                          Capa
                        </span>
                      ) : null}
                      <button
                        type="button"
                        onClick={() => removeStaged(photo.id)}
                        aria-label={`Tirar a foto ${i + 1} da seleção`}
                        data-tooltip={`Tirar a foto ${i + 1} da seleção`}
                        className="absolute top-1.5 right-1.5 flex h-7 w-7 items-center justify-center rounded-full bg-black/70 text-white"
                      >
                        <X size={15} aria-hidden />
                      </button>
                    </li>
                  ))}
                </ul>
              ) : (
                <div className="mt-3">
                  <p className={labelClass}>Sem fotos à mão? Use uma foto de exemplo</p>
                  <div className="mt-1.5 grid grid-cols-4 gap-2">
                    {Object.entries(PHOTOS).slice(0, 8).map(([key, photo]) => (
                      <button
                        key={key}
                        type="button"
                        onClick={() => addExamplePhoto(key)}
                        aria-label={`Usar foto de exemplo: ${photo.label}`}
                        className="overflow-hidden rounded-lg border border-[var(--border)] bg-white"
                      >
                        <img
                          src={photo.src}
                          alt={photo.label}
                          className="aspect-square w-full object-contain"
                          loading="lazy"
                        />
                      </button>
                    ))}
                  </div>
                </div>
              )}
            </section>
          ) : null}

          {/* ================= ETAPA 2 — IDENTIFICAÇÃO ================= */}
          {step === 2 ? (
            <section aria-label="Etapa 2: Identificação">
              <h2 className="flex items-center gap-2 text-base font-extrabold">
                <ScanSearch size={19} aria-hidden />
                Etapa 2 — Identificação da peça
              </h2>
              <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
                A IA de visão lê as fotos em resolução maior (até 1600px)
                para as etiquetas ficarem legíveis: textos e números da peça,
                da etiqueta e da embalagem. Tudo que ela preencher fica
                editável — nada é travado.
              </p>

              <button
                type="button"
                onClick={handleIdentify}
                disabled={identifying}
                className="mt-4 flex w-full items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-3.5 text-base font-bold text-[var(--accent-ink)] disabled:opacity-60"
              >
                {identifying ? (
                  <Loader2 size={20} aria-hidden className="animate-spin" />
                ) : (
                  <Sparkles size={20} aria-hidden />
                )}
                {identifying
                  ? "Lendo as fotos…"
                  : identified
                    ? "Puxar informações da foto de novo"
                    : "Puxar informações da foto"}
              </button>
              {staged.length === 0 ? (
                <p className="mt-2 flex items-start gap-1.5 text-xs text-amber-700 dark:text-amber-400">
                  <AlertTriangle size={14} aria-hidden className="mt-0.5 shrink-0" />
                  Sem fotos na Etapa 1 — a identificação abaixo é só uma
                  demonstração de como os campos chegam preenchidos.
                </p>
              ) : null}

              {identified ? (
                <div className="mt-4 flex flex-col gap-3.5">
                  <div className="rounded-lg bg-[var(--bg)] px-3 py-2.5">
                    <div className="flex items-center justify-between gap-2">
                      <p className="text-sm font-bold">
                        Confiança da identificação
                      </p>
                      <p className="text-sm font-extrabold">
                        {MOCK_ID.confidence.toLocaleString("pt-BR", {
                          minimumFractionDigits: 2,
                        })}
                      </p>
                    </div>
                    <div
                      className="mt-2 h-2 overflow-hidden rounded-full bg-[var(--border)]"
                      role="progressbar"
                      aria-valuenow={Math.round(MOCK_ID.confidence * 100)}
                      aria-valuemin={0}
                      aria-valuemax={100}
                      aria-label="Confiança da identificação"
                    >
                      <div
                        className="h-full rounded-full bg-emerald-500"
                        style={{ width: `${MOCK_ID.confidence * 100}%` }}
                      />
                    </div>
                    <p className="mt-2 text-xs leading-relaxed text-[var(--dim)]">
                      Acima de{" "}
                      {String(props.aiThreshold).replace(".", ",")}, os campos
                      são preenchidos direto. Abaixo de{" "}
                      {String(props.aiThreshold).replace(".", ",")}, o sistema
                      roda uma segunda opinião comparando os veículos
                      candidatos antes de preencher qualquer coisa — palpite
                      fraco não vira dado errado. O corte é definido nas
                      Configurações, em Limites das funções.
                    </p>
                  </div>

                  <div>
                    <p className={labelClass}>Textos lidos nas fotos</p>
                    <ul className="mt-1.5 flex flex-wrap gap-1.5">
                      {MOCK_ID.ocr.map((text) => (
                        <li
                          key={text}
                          className="rounded-full border border-[var(--border)] bg-[var(--bg)] px-2.5 py-1 font-mono text-xs font-semibold"
                        >
                          {text}
                        </li>
                      ))}
                    </ul>
                  </div>

                  <div className="grid grid-cols-2 gap-3">
                    <div className="col-span-2">
                      <label htmlFor="id-peca" className={labelClass}>Peça</label>
                      <input id="id-peca" value={peca} onChange={(e) => setPeca(e.target.value)} className={`${inputClass} mt-1`} />
                    </div>
                    <div>
                      <label htmlFor="id-veiculo" className={labelClass}>Veículo</label>
                      <input id="id-veiculo" value={veiculo} onChange={(e) => setVeiculo(e.target.value)} className={`${inputClass} mt-1`} />
                    </div>
                    <div>
                      <label htmlFor="id-anos" className={labelClass}>Anos</label>
                      <input id="id-anos" value={anos} onChange={(e) => setAnos(e.target.value)} className={`${inputClass} mt-1`} />
                    </div>
                    <div>
                      <label htmlFor="id-lado" className={labelClass}>Lado</label>
                      <select id="id-lado" value={lado} onChange={(e) => setLado(e.target.value)} className={`${inputClass} mt-1`}>
                        <option>Esquerdo</option>
                        <option>Direito</option>
                        <option>Par</option>
                        <option>Não se aplica</option>
                      </select>
                    </div>
                    <div>
                      <label htmlFor="id-condicao" className={labelClass}>Condição</label>
                      <select id="id-condicao" value={condicao} onChange={(e) => setCondicao(e.target.value)} className={`${inputClass} mt-1`}>
                        <option>Novo</option>
                        <option>Usado</option>
                        <option>Recondicionado</option>
                      </select>
                    </div>
                    <div className="col-span-2">
                      <label htmlFor="id-detalhes" className={labelClass}>Detalhes visíveis</label>
                      <textarea id="id-detalhes" value={detalhes} onChange={(e) => setDetalhes(e.target.value)} rows={2} className={`${inputClass} mt-1`} />
                    </div>
                    <div className="col-span-2">
                      <label htmlFor="id-titulo" className={labelClass}>Título montado (editável)</label>
                      <input id="id-titulo" {...FIELDS.createAd.title} value={title} onChange={(e) => setTitle(e.target.value)} className={`${inputClass} mt-1`} />
                    </div>
                  </div>
                </div>
              ) : (
                <p className="mt-4 rounded-lg border border-dashed border-[var(--border)] px-3 py-4 text-center text-sm text-[var(--dim)]">
                  Aperte “Puxar informações da foto” para ver a peça, o
                  veículo, os anos, o lado, a condição e os detalhes chegando
                  preenchidos — com a nota de confiança e os textos lidos.
                </p>
              )}
            </section>
          ) : null}

          {/* ================= ETAPA 3 — PREÇO ================= */}
          {step === 3 ? (
            <section aria-label="Etapa 3: Preço">
              <h2 className="flex items-center gap-2 text-base font-extrabold">
                <TrendingUp size={19} aria-hidden />
                Etapa 3 — Preço pela pesquisa no Mercado Livre
              </h2>
              <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
                Junto com a identificação, o sistema pesquisa anúncios reais
                da mesma peça, veículo, lado e condição no Mercado Livre
                Brasil e calcula o preço pela <strong>mediana</strong> dos
                comparáveis, descartando valores muito fora da faixa. Você
                não digita o preço no escuro: confere e ajusta no final.
              </p>

              {!priceSearched ? (
                <div className="mt-4">
                  <button
                    type="button"
                    onClick={() => setPriceSearched(true)}
                    className="flex w-full items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-3.5 text-base font-bold text-[var(--accent-ink)]"
                  >
                    <Search size={20} aria-hidden />
                    Pesquisar preço no Mercado Livre
                  </button>
                  <p className="mt-2 text-xs leading-relaxed text-[var(--dim)]">
                    Se nenhum comparável for da mesma peça — como o difusor
                    central do Peugeot 207 — o preço fica em branco com
                    aviso, sem inventar valor.
                  </p>
                </div>
              ) : (
                <div className="mt-4 flex flex-col gap-3.5">
                  <div className="grid grid-cols-2 gap-2" aria-label="Resumo da pesquisa de preço">
                    <div className="rounded-lg bg-[var(--bg)] px-3 py-2.5">
                      <p className="text-xs font-bold tracking-wide text-[var(--dim)] uppercase">Preço sugerido (mediana)</p>
                      <p className="mt-0.5 text-xl font-extrabold">{brl.format(priceStats.median)}</p>
                    </div>
                    <div className="rounded-lg bg-[var(--bg)] px-3 py-2.5">
                      <p className="text-xs font-bold tracking-wide text-[var(--dim)] uppercase">Anúncios na média</p>
                      <p className="mt-0.5 text-xl font-extrabold">{priceStats.count}</p>
                    </div>
                    <div className="rounded-lg bg-[var(--bg)] px-3 py-2.5">
                      <p className="text-xs font-bold tracking-wide text-[var(--dim)] uppercase">Mínimo</p>
                      <p className="mt-0.5 text-base font-extrabold">{brl.format(priceStats.min)}</p>
                    </div>
                    <div className="rounded-lg bg-[var(--bg)] px-3 py-2.5">
                      <p className="text-xs font-bold tracking-wide text-[var(--dim)] uppercase">Máximo</p>
                      <p className="mt-0.5 text-base font-extrabold">{brl.format(priceStats.max)}</p>
                    </div>
                  </div>
                  <p className="text-xs text-[var(--dim)]">
                    Confiança do preço: <strong>alta</strong> — {priceStats.count} comparáveis
                    da mesma peça, veículo, lado e condição (lista de
                    demonstração).
                  </p>

                  <ul className="flex flex-col gap-1.5" aria-label="Anúncios comparados">
                    {COMPARABLES.map((comp) => (
                      <li
                        key={comp.title}
                        className="flex items-center justify-between gap-3 rounded-lg border border-[var(--border)] px-3 py-2"
                      >
                        <span className="min-w-0 flex-1 truncate text-sm">{comp.title}</span>
                        <span className="shrink-0 text-sm font-extrabold">{brl.format(comp.price)}</span>
                        <span className="flex shrink-0 items-center gap-1 text-xs font-semibold text-[var(--dim)]">
                          <ExternalLink size={12} aria-hidden />
                          ML
                        </span>
                      </li>
                    ))}
                  </ul>

                  <div>
                    <label htmlFor="price-final" className={labelClass}>Preço final (R$)</label>
                    <input
                      id="price-final"
                      inputMode="decimal"
                      value={finalPrice}
                      onChange={(e) => setFinalPrice(e.target.value)}
                      placeholder="349,00"
                      className={`${inputClass} mt-1`}
                    />
                    <div className="mt-1.5 flex flex-wrap gap-1.5">
                      <button
                        type="button"
                        onClick={() => setFinalPrice(String(priceStats.median).replace(".", ","))}
                        className="rounded-full border border-[var(--border)] px-3 py-1.5 text-xs font-bold"
                      >
                        Aceitar o sugerido ({brl.format(priceStats.median)})
                      </button>
                      {premiumFee != null ? (
                        <span className="rounded-full bg-[var(--bg)] px-3 py-1.5 text-xs font-semibold text-[var(--dim)]">
                          Tarifa Premium 17%: {brl.format(premiumFee)} · você recebe{" "}
                          {brl.format((finalPriceValue ?? 0) - premiumFee)}
                        </span>
                      ) : null}
                    </div>
                    {priceStatus ? (
                      <p
                        className={`mt-2 flex items-center gap-1.5 text-sm font-semibold ${
                          priceStatus.tone === "ok"
                            ? "text-emerald-600 dark:text-emerald-400"
                            : "text-amber-700 dark:text-amber-400"
                        }`}
                        role="status"
                      >
                        {priceStatus.tone === "ok" ? (
                          <BadgeCheck size={16} aria-hidden />
                        ) : (
                          <AlertTriangle size={16} aria-hidden />
                        )}
                        {priceStatus.label}
                      </p>
                    ) : null}
                  </div>
                </div>
              )}
            </section>
          ) : null}

          {/* ================= ETAPA 4 — Nº DA PEÇA ================= */}
          {step === 4 ? (
            <section aria-label="Etapa 4: Número da peça">
              <h2 className="flex items-center gap-2 text-base font-extrabold">
                <Hash size={19} aria-hidden />
                Etapa 4 — Nº da peça e códigos
              </h2>
              <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
                O número da peça e o código OEM são pesquisados junto com a
                identificação. Se a pesquisa não confirmar, o campo fica em
                branco com aviso — sem inventar. Você pode digitar ou corrigir
                o número conferindo na peça, como no farol do Uno, que foi de
                52188590 para 51866513 depois da conferência.
              </p>

              <div className="mt-4 flex flex-col gap-3.5">
                <div>
                  <label htmlFor="part-number" className={labelClass}>Nº da peça</label>
                  <input
                    id="part-number"
                    {...FIELDS.createAd.partNumber}
                    value={partNumber}
                    onChange={(e) => {
                      setPartNumber(e.target.value);
                      setPartConfirmed(false);
                    }}
                    placeholder="Ex.: 51866513"
                    className={`${inputClass} mt-1`}
                  />
                  {partNumber ? (
                    <p className="mt-1.5 flex items-center gap-1.5 text-sm font-semibold">
                      {partConfirmed ? (
                        <>
                          <BadgeCheck size={16} aria-hidden className="text-emerald-600 dark:text-emerald-400" />
                          <span className="text-emerald-600 dark:text-emerald-400">
                            Confirmado na pesquisa · {oem || MOCK_ID.oem}
                          </span>
                        </>
                      ) : (
                        <>
                          <AlertTriangle size={16} aria-hidden className="text-amber-700 dark:text-amber-400" />
                          <span className="text-amber-700 dark:text-amber-400">
                            Digitado/corrigido por você — confira na peça antes de publicar.
                          </span>
                        </>
                      )}
                    </p>
                  ) : (
                    <p className="mt-1.5 text-sm text-[var(--dim)]">
                      Não confirmado na pesquisa — ficou em branco, sem inventar número.
                    </p>
                  )}
                </div>

                <div className="grid grid-cols-2 gap-3">
                  <div>
                    <label htmlFor="ad-barcode" className={labelClass}>
                      <span className="flex items-center gap-1.5">
                        <Barcode size={14} aria-hidden />
                        Código de barras
                      </span>
                    </label>
                    <input
                      id="ad-barcode"
                      ref={barcodeRef}
                      {...FIELDS.createAd.barcode}
                      value={barcode}
                      onChange={(e) => setBarcode(e.target.value)}
                      placeholder="7890000000000"
                      autoComplete="off"
                      className={`${inputClass} mt-1`}
                    />
                  </div>
                  <div>
                    <label htmlFor="ad-sku" className={labelClass}>SKU / código interno</label>
                    <input
                      id="ad-sku"
                      ref={skuRef}
                      {...FIELDS.createAd.sku}
                      value={sku}
                      onChange={(e) => setSku(e.target.value)}
                      placeholder="FAR-UNO-LE"
                      className={`${inputClass} mt-1`}
                    />
                  </div>
                  <div>
                    <label htmlFor="ad-stock" className={labelClass}>Estoque</label>
                    <input
                      id="ad-stock"
                      {...FIELDS.createAd.stock}
                      type="number"
                      value={stock}
                      onChange={(e) => setStock(e.target.value)}
                      placeholder="0"
                      className={`${inputClass} mt-1`}
                    />
                  </div>
                </div>

                <div>
                  <label htmlFor="ad-notes" className={labelClass}>Observações internas</label>
                  <textarea
                    id="ad-notes"
                    {...FIELDS.createAd.notes}
                    value={notes}
                    onChange={(e) => setNotes(e.target.value)}
                    rows={2}
                    placeholder="Ex.: conferir aplicação antes de publicar"
                    className={`${inputClass} mt-1`}
                  />
                </div>
              </div>
            </section>
          ) : null}

          {/* ================= ETAPA 5 — REVISÃO ================= */}
          {step === 5 ? (
            <section aria-label="Etapa 5: Revisão">
              <h2 className="flex items-center gap-2 text-base font-extrabold">
                <ListChecks size={19} aria-hidden />
                Etapa 5 — Revisão antes de publicar
              </h2>
              <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
                Tudo junto para conferir. Se tiver algo errado, volte na
                etapa e corrija — nada do que já foi preenchido se perde.
              </p>

              {staged.length > 0 ? (
                <ul className="mt-4 grid grid-cols-4 gap-2" aria-label="Fotos do anúncio">
                  {staged.slice(0, 8).map((photo, i) => (
                    <li key={photo.id} className="relative">
                      <img
                        src={photo.src}
                        alt={`Foto ${i + 1}: ${photo.label}`}
                        className="aspect-square w-full rounded-lg border border-[var(--border)] bg-white object-contain"
                      />
                      {i === 0 ? (
                        <span className="absolute top-1 left-1 rounded-full bg-[var(--text)] px-1.5 py-0.5 text-[10px] font-bold text-[var(--bg)]">
                          Capa
                        </span>
                      ) : null}
                    </li>
                  ))}
                </ul>
              ) : (
                <p className="mt-4 rounded-lg bg-[var(--bg)] px-3 py-2.5 text-sm text-[var(--dim)]">
                  Sem fotos — volte à Etapa 1 para adicionar (a primeira vira a capa).
                </p>
              )}
              <p className="mt-2 text-xs font-semibold text-[var(--dim)]">
                Nº de fotos do Allef: {staged.length}
              </p>

              <dl className="mt-4 flex flex-col gap-2 text-sm">
                <div className="flex gap-2">
                  <dt className="w-28 shrink-0 font-bold text-[var(--dim)]">Título</dt>
                  <dd className="min-w-0 flex-1 font-semibold">{title || "—"}</dd>
                </div>
                <div className="flex gap-2">
                  <dt className="w-28 shrink-0 font-bold text-[var(--dim)]">Veículo</dt>
                  <dd className="flex-1">{veiculo ? `${veiculo} · ${anos}` : "—"}</dd>
                </div>
                <div className="flex gap-2">
                  <dt className="w-28 shrink-0 font-bold text-[var(--dim)]">Lado / condição</dt>
                  <dd className="flex-1">{lado} · {condicao}</dd>
                </div>
                <div className="flex gap-2">
                  <dt className="w-28 shrink-0 font-bold text-[var(--dim)]">Nº da peça</dt>
                  <dd className="flex-1">
                    {partNumber || "—"}{" "}
                    {partNumber ? (
                      <span className="text-xs font-semibold text-[var(--dim)]">
                        ({partConfirmed ? "confirmado" : "a conferir"})
                      </span>
                    ) : null}
                  </dd>
                </div>
                <div className="flex gap-2">
                  <dt className="w-28 shrink-0 font-bold text-[var(--dim)]">Preço</dt>
                  <dd className="flex-1">
                    Sugerido {brl.format(priceStats.median)} · Final{" "}
                    <strong>{finalPriceValue != null ? brl.format(finalPriceValue) : "—"}</strong>
                    {premiumFee != null ? (
                      <span className="block text-xs text-[var(--dim)]">
                        Tarifa Premium (17%): {brl.format(premiumFee)} · você recebe{" "}
                        {brl.format((finalPriceValue ?? 0) - premiumFee)}
                      </span>
                    ) : null}
                  </dd>
                </div>
              </dl>

              <div className="mt-4">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <p className={labelClass}>Texto do anúncio</p>
                  <button
                    type="button"
                    onClick={handleGenerateText}
                    disabled={generatingText}
                    className="flex items-center gap-1.5 rounded-full border border-[var(--border)] px-3 py-1.5 text-xs font-bold disabled:opacity-60"
                  >
                    {generatingText ? (
                      <Loader2 size={13} aria-hidden className="animate-spin" />
                    ) : (
                      <Sparkles size={13} aria-hidden />
                    )}
                    {generatingText
                      ? "Gerando texto…"
                      : "Gerar texto com IA (demonstração)"}
                  </button>
                </div>
                <textarea
                  aria-label="Texto do anúncio"
                  value={adText}
                  onChange={(e) => setAdText(e.target.value)}
                  rows={7}
                  className={`${inputClass} mt-1.5`}
                />
                <p className="mt-1.5 text-xs leading-relaxed text-[var(--dim)]">
                  É este texto que vai no meio do HTML da identidade visual,
                  entre o cabeçalho e o rodapé padrão. O botão de gerar monta
                  uma versão mais completa a partir dos dados da peça
                  (demonstração — no sistema real, quem gera é o backend) e
                  você pode editar tudo antes de publicar.
                </p>
              </div>

              <div className="mt-4">
                <p className={labelClass}>Descrição pronta</p>
                <pre className="mt-1.5 rounded-lg bg-[var(--bg)] px-3 py-2.5 font-sans text-sm whitespace-pre-wrap">
                  {finalDescription}
                </pre>
              </div>

              {adHtml ? (
                <div className="mt-4">
                  <p className={`${labelClass} flex items-center gap-1.5`}>
                    <FileCode2 size={14} aria-hidden />
                    Identidade visual do anúncio (HTML)
                  </p>
                  <div className="mt-1.5">
                    <AdHtmlPreview html={adHtml} />
                  </div>
                  <p className="mt-1.5 text-xs leading-relaxed text-[var(--dim)]">
                    É um HTML só para todos os anúncios: frete, envio,
                    garantia, pagamento e devoluções vão escritos dentro
                    dele. Mudou nas Configurações, já aparece aqui e nos
                    anúncios do Painel.
                  </p>
                </div>
              ) : (
                <p className="mt-4 rounded-lg bg-[var(--bg)] px-3 py-2.5 text-xs leading-relaxed text-[var(--dim)]">
                  A identidade visual em HTML está desligada nas
                  Configurações — este anúncio sai só com a descrição.
                </p>
              )}

              <div className="mt-4">
                <p className={labelClass}>Checklist fixo</p>
                <ul className="mt-1.5 flex flex-col gap-1.5 text-sm">
                  {[
                    "Anúncio sempre Premium",
                    "Opções extras em “Não”",
                    "“Vendedor Allef” no final da descrição",
                    "Fotos do Allef mantidas",
                    "Imagens de catálogo removidas",
                  ].map((item) => (
                    <li key={item} className="flex items-center gap-2">
                      <span className="flex h-5 w-5 shrink-0 items-center justify-center rounded-full bg-emerald-100 text-emerald-700 dark:bg-emerald-950 dark:text-emerald-300">
                        <Check size={13} aria-hidden />
                      </span>
                      {item}
                    </li>
                  ))}
                </ul>
              </div>

              {saveError ? (
                <p className="mt-3 text-sm text-red-600">{saveError}</p>
              ) : null}
            </section>
          ) : null}

          {/* ================= ETAPA 6 — PUBLICADO ================= */}
          {step === 6 ? (
            <section aria-label="Etapa 6: Publicado" className="text-center">
              <span className="mx-auto flex h-14 w-14 items-center justify-center rounded-full bg-emerald-100 text-emerald-700 dark:bg-emerald-950 dark:text-emerald-300">
                <PackageCheck size={28} aria-hidden />
              </span>
              <h2 className="mt-3 text-lg font-extrabold">
                Anúncio na etapa Publicado
              </h2>
              <p className="mx-auto mt-1 max-w-md text-sm leading-relaxed text-[var(--dim)]">
                O registro ficou salvo no painel com o número do anúncio. A
                publicação no Mercado Livre em si continua sendo feita na
                conversa, com o Chrome logado na conta STAND_DAS_PECAS — o
                sistema organiza o fluxo e guarda o registro, sem publicar
                sozinho pela API.
              </p>
              <div className="mx-auto mt-4 flex max-w-sm flex-col gap-2 rounded-lg bg-[var(--bg)] px-4 py-3 text-left">
                <p className="flex items-center justify-between gap-2 text-sm">
                  <span className="font-bold text-[var(--dim)]">Nº do anúncio (MLB)</span>
                  <span className="font-mono font-extrabold">{mlb ?? "—"}</span>
                </p>
                <p className="flex items-center justify-between gap-2 text-sm">
                  <span className="font-bold text-[var(--dim)]">Status</span>
                  <span className="rounded-full bg-sky-500 px-2.5 py-0.5 text-xs font-extrabold text-white shadow-[0_0_10px_rgba(56,189,248,0.8)]">
                    Ativo
                  </span>
                </p>
                <p className="flex items-center justify-between gap-2 text-sm">
                  <span className="font-bold text-[var(--dim)]">Título</span>
                  <span className="min-w-0 flex-1 truncate text-right font-semibold">{title}</span>
                </p>
              </div>
              <button
                type="button"
                onClick={props.onSaved}
                className="mt-5 w-full rounded-[var(--radius)] bg-[var(--accent)] px-4 py-3 text-base font-bold text-[var(--accent-ink)]"
              >
                Ver no painel
              </button>
            </section>
          ) : null}

          {/* ----- Wizard navigation ----- */}
          {step < 6 ? (
            <div className="mt-6 flex gap-2 border-t border-[var(--border)] pt-4">
              {step > 1 ? (
                <button
                  type="button"
                  onClick={() => setStep(step - 1)}
                  className="flex items-center gap-1.5 rounded-[var(--radius)] border border-[var(--border)] px-4 py-2.5 font-semibold"
                >
                  <ArrowLeft size={16} aria-hidden />
                  Voltar
                </button>
              ) : (
                <button
                  type="button"
                  onClick={props.onBack}
                  className="rounded-[var(--radius)] border border-[var(--border)] px-4 py-2.5 font-semibold"
                >
                  Cancelar
                </button>
              )}
              {step < 5 ? (
                <button
                  type="button"
                  onClick={() => setStep(step + 1)}
                  className="flex flex-1 items-center justify-center gap-1.5 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 font-bold text-[var(--accent-ink)]"
                >
                  Continuar para {FLOW_STEPS[step]?.label ?? "a próxima etapa"}
                  <ArrowRight size={16} aria-hidden />
                </button>
              ) : props.canPublish ? (
                <button
                  type="button"
                  onClick={handleConfirmPublish}
                  disabled={saveMutation.isPending}
                  className="flex flex-1 items-center justify-center gap-1.5 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 font-bold text-[var(--accent-ink)] disabled:opacity-60"
                >
                  <PackageCheck size={17} aria-hidden />
                  {saveMutation.isPending ? "Publicando…" : "Confirmar e publicar"}
                </button>
              ) : (
                <p className="flex flex-1 items-center justify-center gap-1.5 rounded-[var(--radius)] bg-[var(--bg)] px-4 py-2.5 text-center text-sm font-semibold text-[var(--dim)]">
                  <Lock size={15} aria-hidden className="shrink-0" />
                  Sem permissão para publicar — o admin libera nas Configurações
                </p>
              )}
            </div>
          ) : null}
        </div>
        <p className="mx-auto mt-3 w-full max-w-2xl text-center text-xs text-[var(--dim)]">
          Demonstração visual do fluxo: a identificação, a pesquisa de preço e
          o número da peça usam dados de exemplo para mostrar como cada etapa
          vai funcionar.
        </p>
      </main>
    </>
  );
}
