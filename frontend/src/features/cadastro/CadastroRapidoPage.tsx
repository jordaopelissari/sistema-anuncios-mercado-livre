import { useEffect, useMemo, useRef, useState } from "react";
import { useMutation } from "@tanstack/react-query";
import { AlertTriangle, ArrowLeft, ArrowRight, BadgeCheck, Barcode, Camera, Check, ClipboardList, FileCode2, Hash, Images, ListChecks, Loader2, Lock, LogOut, PackageCheck, Search, ShieldCheck, Sparkles, Trophy, X } from "lucide-react";
import { api } from "../../api/client";
import { brl, type Ad, type Stage } from "../../components/shared";
import { AdHtmlPreview } from "../anuncios/AdHtmlPreview";
import { parsePriceInput, priceStockErrors } from "../anuncios/ad-helpers";
import { FIELDS, buildAdHtml, suggestedAdText, type AdTemplate, type LookupProduct } from "../../lib/app-helpers";
import { PHOTOS } from "../../lib/photos";
import { CatalogSheetPicker } from "./CatalogSheetPicker";
import type { CatalogSheet } from "../../api/types";

// Short cadastro flow used when the cadastro receives the part by SKU
// or barcode, or straight from the Mercado Livre catalog sheet
// (buy box): the product data is simpler there and already known, so
// a plain consultation fills everything — NO photo analysis. The
// photos only fill the ad. Five steps: Código/Catálogo → Dados →
// Fotos → Revisão → Publicado. In catalog mode step 1 is the sheet
// search itself: the client arrives with a new part, the sheet is
// found by name and the ad publishes linked to it, disputing the
// page highlight; with no sheet it follows as a standalone ad.
export function CadastroRapidoPage(props: {
  ad: Ad | null;
  storeId: string;
  mode: "sku" | "codigo_barras" | "catalogo";
  catalogPageSize: number;
  adTemplate: AdTemplate;
  canPublish: boolean;
  onBack: () => void;
  onLogout: () => void;
  onSaved: () => void;
}) {
  const editing = props.ad;
  const isSku = props.mode === "sku";
  const isCatalog = props.mode === "catalogo";
  const [step, setStep] = useState(1);

  // ----- Etapa 1 — consulta pelo código ------------------------------------
  const [code, setCode] = useState(
    (isSku ? editing?.sku : editing?.barcode) ?? "",
  );
  const [lookupState, setLookupState] = useState<
    "idle" | "searching" | "found" | "notfound"
  >("idle");
  const [foundProduct, setFoundProduct] = useState<LookupProduct | null>(null);
  const codeRef = useRef<HTMLInputElement>(null);
  useEffect(() => {
    codeRef.current?.focus({ preventScroll: true });
  }, []);

  // ----- Dados da peça -------------------------------------------------------
  const [title, setTitle] = useState(editing?.title ?? "");
  const [veiculo, setVeiculo] = useState("");
  const [anos, setAnos] = useState("");
  const [lado, setLado] = useState("Não se aplica");
  const [condicao, setCondicao] = useState("Novo");
  const [detalhes, setDetalhes] = useState("");
  const [partNumber, setPartNumber] = useState(editing?.part_number ?? "");
  const [oem, setOem] = useState(editing?.oem_code ?? "");
  const [finalPrice, setFinalPrice] = useState(
    editing?.price != null ? String(editing.price).replace(".", ",") : "",
  );
  const [stock, setStock] = useState(
    editing?.stock != null ? String(editing.stock) : "",
  );
  const [sku, setSku] = useState(editing?.sku ?? "");
  const [barcode, setBarcode] = useState(editing?.barcode ?? "");
  const [notes, setNotes] = useState(editing?.notes ?? "");
  // Catalog sheet chosen for a NEW part: publishing linked to the
  // sheet enters the buy-box dispute; null = standalone ad.
  const [catalogSheet, setCatalogSheet] = useState<CatalogSheet | null>(null);

  // ----- Fotos (só para preencher o anúncio) ---------------------------------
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

  // Choosing a catalog sheet (step 1 in catalog mode, step 2 in the
  // code modes) clones the standard listing: title, condition, part
  // number and cover photo come from the sheet; price, stock and
  // freight stay with the user.
  function handleSelectSheet(sheet: CatalogSheet | null) {
    setCatalogSheet(sheet);
    if (sheet) {
      setTitle(sheet.title);
      setCondicao("Novo");
      if (sheet.part_number) setPartNumber(sheet.part_number);
      if (sheet.photo_key && PHOTOS[sheet.photo_key]) {
        const photo = PHOTOS[sheet.photo_key]!;
        setStaged((prev) =>
          prev.length > 0
            ? prev
            : [
                {
                  id: "ficha",
                  src: photo.src,
                  label: photo.label,
                  exampleKey: sheet.photo_key,
                },
              ],
        );
      }
    }
  }

  // ----- Consulta (mock simples, sem análise de foto) ------------------------
  const lookupMutation = useMutation({
    mutationFn: async (value: string) =>
      await api.lookupByCode({ mode: props.mode, code: value }),
    onSuccess: (data) => {
      if (data.found && data.product) {
        const p = data.product;
        setFoundProduct(p);
        setLookupState("found");
        setTitle(p.title);
        setVeiculo(p.vehicle);
        setAnos(p.years);
        setLado(p.side);
        setCondicao(p.condition);
        setPartNumber(p.part_number);
        setOem(p.oem);
        setFinalPrice(String(p.price).replace(".", ","));
        setStock(String(p.stock));
        setSku(p.sku);
        setBarcode(p.barcode);
        // The consultation already brings the part's registered photo —
        // it enters as the cover, just to fill the ad.
        if (p.photo_key && PHOTOS[p.photo_key]) {
          const photo = PHOTOS[p.photo_key]!;
          setStaged((prev) =>
            prev.length > 0
              ? prev
              : [
                  {
                    id: "consulta",
                    src: photo.src,
                    label: photo.label,
                    exampleKey: p.photo_key,
                  },
                ],
          );
        }
      } else {
        setFoundProduct(null);
        setLookupState("notfound");
        if (isSku) setSku(code.trim().toUpperCase());
        else setBarcode(code.trim());
      }
    },
    onError: () => setLookupState("notfound"),
  });

  function handleLookup(value: string = "") {
    const target = (value || code).trim();
    if (!target) return;
    if (value) setCode(value);
    setLookupState("searching");
    lookupMutation.mutate(target);
  }

  // ----- Revisão -------------------------------------------------------------
  const finalPriceValue = parsePriceInput(finalPrice);
  const premiumFee = finalPriceValue != null ? finalPriceValue * 0.17 : null;
  // Price and stock are required to publish (Mercado Livre rule): the
  // errors show next to the fields after the first blocked attempt.
  const fieldErrors = priceStockErrors(finalPriceValue, stock);
  const [showFieldErrors, setShowFieldErrors] = useState(false);

  function handleContinue() {
    if (step === 2 && (fieldErrors.price || fieldErrors.stock)) {
      setShowFieldErrors(true);
      return;
    }
    setStep(step + 1);
  }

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
    return lines.filter((l) => l !== "").join("\n");
  }, [title, veiculo, anos, lado, condicao, detalhes, partNumber]);

  const [adText, setAdText] = useState("");
  const [generatingText, setGeneratingText] = useState(false);
  const adTextSeededRef = useRef(false);
  useEffect(() => {
    if (step === 4 && !adTextSeededRef.current) {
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

  const finalDescription = adText || baseDescription;
  const adHtml = props.adTemplate.enabled
    ? buildAdHtml(props.adTemplate, finalDescription)
    : null;

  // ----- Salvar ---------------------------------------------------------------
  const [mlb, setMlb] = useState<string | null>(editing?.ml_id ?? null);
  const [saveError, setSaveError] = useState<string | null>(null);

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
        condition: condicao.toLowerCase(),
        catalogProductId: catalogSheet?.catalog_product_id ?? "",
        catalogListing: catalogSheet != null,
      };
      return editing
        ? await api.updateAd({ id: editing.id, ...payload })
        : await api.createAd({ storeId: props.storeId, ...payload });
    },
    onSuccess: () => setStep(5),
    onError: () =>
      setSaveError("Não foi possível salvar o anúncio. Confira os campos e tente de novo."),
  });

  function handleConfirmPublish() {
    if (!title.trim()) {
      setSaveError("Dê um título ao anúncio antes de publicar (Etapa 2).");
      return;
    }
    if (fieldErrors.price || fieldErrors.stock) {
      setShowFieldErrors(true);
      setSaveError(
        "Preço e estoque são obrigatórios para publicar — confira a Etapa 2.",
      );
      setStep(2);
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
    {
      n: 1,
      label: isCatalog ? "Catálogo" : isSku ? "SKU" : "Código",
      icon: isCatalog ? Trophy : isSku ? Hash : Barcode,
    },
    { n: 2, label: "Dados", icon: ClipboardList },
    { n: 3, label: "Fotos", icon: Camera },
    { n: 4, label: "Revisão", icon: ListChecks },
    { n: 5, label: "Publicado", icon: PackageCheck },
  ];
  const currentStepMeta = FLOW_STEPS[step - 1] ?? FLOW_STEPS[0]!;
  // Demo codes are the four NEW catalog/buy-box scenarios (Monroe,
  // battery, brake pad, fuel pump), so step 1 already returns the same
  // product whose sheet step 2 searches. Used examples stay out of the
  // catalog scheme.
  const demoCodes = isSku
    ? ["AMT-TRS-MNR", "BAT-BSH-60D", "PST-FRT-JG4", "BMB-UNV-3BAR"]
    : ["7896006006062", "7894004004048", "7892002002024", "7893003003031"];

  return (
    <>
      <div className="bg-[var(--header-bg)] text-[var(--header-text)]">
        <div className="mx-auto w-full max-w-5xl px-4 pt-safe pb-5">
          <div className="mt-4 flex items-center gap-3">
            <button
              type="button"
              onClick={props.onBack}
              aria-label="Voltar à página inicial do painel"
              className="group flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--header-border)] px-3 py-2 text-sm font-bold"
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
                {isCatalog
                  ? "Cadastro pelo catálogo do Mercado Livre — publica ligado à ficha e disputa o destaque (buy box)."
                  : `Cadastro por ${isSku ? "SKU" : "código de barras"} — consulta direta, sem análise da foto.`}
              </p>
            </div>
            <button
              type="button"
              onClick={props.onLogout}
              aria-label="Sair da área do admin"
              className="flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--header-border)] px-3 py-2 text-sm font-bold"
            >
              <LogOut size={16} aria-hidden />
              Sair
            </button>
          </div>

          <div className="mt-5" aria-label={`Etapa ${step} de 5: ${currentStepMeta.label}`}>
            <div className="flex gap-1.5" aria-hidden>
              {FLOW_STEPS.map((s) => (
                <span
                  key={s.n}
                  className={`h-1.5 flex-1 rounded-full ${
                    s.n <= step ? "bg-[var(--accent)]" : "bg-[var(--header-border)]"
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
          {/* ================= ETAPA 1 — CATÁLOGO (BUY BOX) ================= */}
          {step === 1 && isCatalog ? (
            <section aria-label="Etapa 1: Buscar no catálogo">
              <h2 className="flex items-center gap-2 text-base font-extrabold">
                <Trophy size={19} aria-hidden />
                Etapa 1 — Buscar no catálogo (buy box)
              </h2>
              <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
                O cliente chegou com um produto novo que já tem página no
                Mercado Livre? Consulte a ficha pelo nome — por exemplo{" "}
                <strong>amortecedor Monroe</strong> — e publique ligado a
                ela: título, foto e especificações vêm da ficha, seu
                anúncio entra na disputa do destaque da página e você só
                define <strong>preço, estoque e frete</strong> nas próximas
                etapas.
              </p>

              <div className="mt-4">
                <CatalogSheetPicker
                  storeId={props.storeId}
                  pageSize={props.catalogPageSize}
                  initialQuery=""
                  selected={catalogSheet}
                  onSelect={handleSelectSheet}
                />
              </div>

              {catalogSheet ? (
                <p className="mt-3 text-sm text-[var(--dim)]">
                  Ficha escolhida — continue para os dados do anúncio e
                  defina preço, estoque e frete.
                </p>
              ) : (
                <button
                  type="button"
                  onClick={() => setStep(2)}
                  className="mt-3 w-full rounded-[var(--radius)] border border-[var(--border)] px-4 py-3 text-sm font-bold"
                >
                  Não achei a ficha — seguir como anúncio avulso
                </button>
              )}
            </section>
          ) : null}

          {/* ================= ETAPA 1 — CÓDIGO ================= */}
          {step === 1 && !isCatalog ? (
            <section aria-label={isSku ? "Etapa 1: SKU" : "Etapa 1: Código de barras"}>
              <h2 className="flex items-center gap-2 text-base font-extrabold">
                {isSku ? (
                  <Hash size={19} aria-hidden />
                ) : (
                  <Barcode size={19} aria-hidden />
                )}
                Etapa 1 — {isSku ? "Digite o SKU" : "Digite ou leia o código de barras"}
              </h2>
              <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
                Neste modo as informações da peça são mais simples e já estão
                cadastradas: a consulta pelo código traz título, aplicação,
                nº da peça, preço de referência e estoque de uma vez —{" "}
                <strong>sem analisar foto nenhuma</strong>.
              </p>

              <div className="mt-4">
                <label htmlFor="quick-code" className={labelClass}>
                  {isSku ? "SKU / código interno" : "Código de barras (EAN)"}
                </label>
                <input
                  id="quick-code"
                  ref={codeRef}
                  {...FIELDS.lookupByCode.code}
                  value={code}
                  onChange={(e) => {
                    setCode(e.target.value);
                    setLookupState("idle");
                  }}
                  onKeyDown={(e) => {
                    if (e.key === "Enter") {
                      e.preventDefault();
                      handleLookup();
                    }
                  }}
                  placeholder={isSku ? "Ex.: AMT-TRS-MNR" : "Ex.: 7896006006062"}
                  autoComplete="off"
                  className={`${inputClass} mt-1 font-mono text-base`}
                />
              </div>
              <button
                type="button"
                onClick={() => handleLookup()}
                disabled={lookupState === "searching" || !code.trim()}
                className="mt-3 flex w-full items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-3.5 text-base font-bold text-[var(--accent-ink)] disabled:opacity-60"
              >
                {lookupState === "searching" ? (
                  <Loader2 size={20} aria-hidden className="animate-spin" />
                ) : (
                  <Search size={20} aria-hidden />
                )}
                {lookupState === "searching"
                  ? "Consultando…"
                  : `Consultar ${isSku ? "SKU" : "código de barras"}`}
              </button>

              <div className="mt-3 flex flex-wrap items-center gap-1.5">
                <span className="text-xs text-[var(--dim)]">
                  Códigos de demonstração:
                </span>
                {demoCodes.map((demo) => (
                  <button
                    key={demo}
                    type="button"
                    onClick={() => handleLookup(demo)}
                    className="rounded-full border border-[var(--border)] px-2.5 py-1 font-mono text-xs font-semibold"
                  >
                    {demo}
                  </button>
                ))}
              </div>

              {lookupState === "found" && foundProduct ? (
                <div className="mt-4 rounded-lg border border-emerald-300 bg-emerald-50 px-3 py-3 dark:border-emerald-900 dark:bg-emerald-950/40">
                  <p className="flex items-center gap-1.5 text-sm font-bold text-emerald-700 dark:text-emerald-300">
                    <BadgeCheck size={16} aria-hidden />
                    Peça encontrada na consulta
                  </p>
                  <div className="mt-2 flex gap-3">
                    {foundProduct.photo_key && PHOTOS[foundProduct.photo_key] ? (
                      <img
                        src={PHOTOS[foundProduct.photo_key]!.src}
                        alt={PHOTOS[foundProduct.photo_key]!.label}
                        className="h-16 w-16 shrink-0 rounded-lg border border-[var(--border)] bg-white object-contain"
                      />
                    ) : null}
                    <div className="min-w-0 text-sm">
                      <p className="font-bold">{foundProduct.title}</p>
                      <p className="text-[var(--dim)]">
                        {foundProduct.vehicle} · {foundProduct.years} ·{" "}
                        {foundProduct.condition}
                      </p>
                      <p className="text-[var(--dim)]">
                        Nº da peça {foundProduct.part_number} · Referência{" "}
                        <strong className="text-[var(--text)]">
                          {brl.format(foundProduct.price)}
                        </strong>{" "}
                        · Estoque {foundProduct.stock}
                      </p>
                    </div>
                  </div>
                  <p className="mt-2 text-xs text-[var(--dim)]">
                    Os dados já preencheram a Etapa 2 — confira e ajuste o
                    que precisar. A foto cadastrada da peça entrou como capa;
                    dá para trocar na Etapa 3.
                  </p>
                </div>
              ) : null}

              {lookupState === "notfound" ? (
                <div className="mt-4 rounded-lg border border-amber-300 bg-amber-50 px-3 py-3 dark:border-amber-900 dark:bg-amber-950/40">
                  <p className="flex items-center gap-1.5 text-sm font-bold text-amber-800 dark:text-amber-300">
                    <AlertTriangle size={16} aria-hidden />
                    Código não encontrado na base de demonstração
                  </p>
                  <p className="mt-1 text-sm text-[var(--dim)]">
                    Sem problema: continue e preencha os dados manualmente na
                    Etapa 2 — o código digitado já fica guardado no anúncio.
                  </p>
                </div>
              ) : null}
            </section>
          ) : null}

          {/* ================= ETAPA 2 — DADOS ================= */}
          {step === 2 ? (
            <section aria-label="Etapa 2: Dados da peça">
              <h2 className="flex items-center gap-2 text-base font-extrabold">
                <ClipboardList size={19} aria-hidden />
                Etapa 2 — Dados da peça
              </h2>
              <p className="mt-1 flex items-start gap-1.5 text-sm leading-relaxed text-[var(--dim)]">
                <ShieldCheck size={15} aria-hidden className="mt-0.5 shrink-0" />
                {isCatalog
                  ? "Dados vindos da ficha do catálogo — defina preço, estoque e frete. Tudo fica editável."
                  : "Dados vindos da consulta pelo código — nenhuma foto foi analisada neste modo. Tudo fica editável."}
              </p>

              <div className="mt-4">
                <CatalogSheetPicker
                  storeId={props.storeId}
                  pageSize={props.catalogPageSize}
                  initialQuery={title}
                  selected={catalogSheet}
                  onSelect={handleSelectSheet}
                />
              </div>

              <div className="mt-4 grid grid-cols-2 gap-3">
                <div className="col-span-2">
                  <label htmlFor="q-titulo" className={labelClass}>Título</label>
                  <input id="q-titulo" {...FIELDS.createAd.title} value={title} onChange={(e) => setTitle(e.target.value)} className={`${inputClass} mt-1`} />
                </div>
                <div>
                  <label htmlFor="q-veiculo" className={labelClass}>Veículo</label>
                  <input id="q-veiculo" value={veiculo} onChange={(e) => setVeiculo(e.target.value)} className={`${inputClass} mt-1`} />
                </div>
                <div>
                  <label htmlFor="q-anos" className={labelClass}>Anos</label>
                  <input id="q-anos" value={anos} onChange={(e) => setAnos(e.target.value)} className={`${inputClass} mt-1`} />
                </div>
                <div>
                  <label htmlFor="q-lado" className={labelClass}>Lado</label>
                  <select id="q-lado" value={lado} onChange={(e) => setLado(e.target.value)} className={`${inputClass} mt-1`}>
                    <option>Esquerdo</option>
                    <option>Direito</option>
                    <option>Par</option>
                    <option>Não se aplica</option>
                  </select>
                </div>
                <div>
                  <label htmlFor="q-condicao" className={labelClass}>Condição</label>
                  <select id="q-condicao" value={condicao} onChange={(e) => setCondicao(e.target.value)} className={`${inputClass} mt-1`}>
                    <option>Novo</option>
                    <option>Usado</option>
                    <option>Recondicionado</option>
                  </select>
                </div>
                <div>
                  <label htmlFor="q-part" className={labelClass}>Nº da peça</label>
                  <input id="q-part" {...FIELDS.createAd.partNumber} value={partNumber} onChange={(e) => setPartNumber(e.target.value)} placeholder="Ex.: 51866513" className={`${inputClass} mt-1`} />
                </div>
                <div>
                  <label htmlFor="q-oem" className={labelClass}>Código OEM</label>
                  <input id="q-oem" {...FIELDS.createAd.oemCode} value={oem} onChange={(e) => setOem(e.target.value)} placeholder="Ex.: OEM Fiat 51866513" className={`${inputClass} mt-1`} />
                </div>
                <div className="col-span-2">
                  <label htmlFor="q-detalhes" className={labelClass}>Detalhes</label>
                  <textarea id="q-detalhes" value={detalhes} onChange={(e) => setDetalhes(e.target.value)} rows={2} className={`${inputClass} mt-1`} />
                </div>
                <div>
                  <label htmlFor="q-price" className={labelClass}>Preço final (R$)</label>
                  <input id="q-price" inputMode="decimal" value={finalPrice} onChange={(e) => setFinalPrice(e.target.value)} placeholder="349,90" className={`${inputClass} mt-1`} />
                  {foundProduct ? (
                    <p className="mt-1 text-xs text-[var(--dim)]">
                      Referência da consulta: {brl.format(foundProduct.price)}
                    </p>
                  ) : null}
                  {premiumFee != null ? (
                    <p className="mt-1 text-xs text-[var(--dim)]">
                      Tarifa Premium 17%: {brl.format(premiumFee)} · você
                      recebe {brl.format((finalPriceValue ?? 0) - premiumFee)}
                    </p>
                  ) : null}
                  {showFieldErrors && fieldErrors.price ? (
                    <p className="mt-1 text-xs font-semibold text-red-600">
                      {fieldErrors.price}
                    </p>
                  ) : null}
                </div>
                <div>
                  <label htmlFor="q-stock" className={labelClass}>Estoque</label>
                  <input id="q-stock" {...FIELDS.createAd.stock} type="number" min="1" value={stock} onChange={(e) => setStock(e.target.value)} placeholder="0" className={`${inputClass} mt-1`} />
                  {showFieldErrors && fieldErrors.stock ? (
                    <p className="mt-1 text-xs font-semibold text-red-600">
                      {fieldErrors.stock}
                    </p>
                  ) : null}
                </div>
                <div>
                  <label htmlFor="q-sku" className={labelClass}>SKU / código interno</label>
                  <input id="q-sku" {...FIELDS.createAd.sku} value={sku} onChange={(e) => setSku(e.target.value)} placeholder="AMT-TRS-MNR" className={`${inputClass} mt-1`} />
                </div>
                <div>
                  <label htmlFor="q-barcode" className={labelClass}>Código de barras</label>
                  <input id="q-barcode" {...FIELDS.createAd.barcode} value={barcode} onChange={(e) => setBarcode(e.target.value)} placeholder="7890000000000" autoComplete="off" className={`${inputClass} mt-1`} />
                </div>
                <div className="col-span-2">
                  <label htmlFor="q-notes" className={labelClass}>Observações internas</label>
                  <textarea id="q-notes" {...FIELDS.createAd.notes} value={notes} onChange={(e) => setNotes(e.target.value)} rows={2} placeholder="Ex.: conferir aplicação antes de publicar" className={`${inputClass} mt-1`} />
                </div>
              </div>
            </section>
          ) : null}

          {/* ================= ETAPA 3 — FOTOS ================= */}
          {step === 3 ? (
            <section aria-label="Etapa 3: Fotos">
              <h2 className="flex items-center gap-2 text-base font-extrabold">
                <Camera size={19} aria-hidden />
                Etapa 3 — Fotos (só para preencher o anúncio)
              </h2>
              <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
                Neste modo a foto <strong>não é analisada</strong>: ela entra
                no anúncio como está, só para ilustrar a peça. A primeira
                foto vira a <strong>capa</strong>. Antes de salvar dá para
                tirar uma foto da seleção; depois de salvo, a foto não tem
                botão de excluir.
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

          {/* ================= ETAPA 4 — REVISÃO ================= */}
          {step === 4 ? (
            <section aria-label="Etapa 4: Revisão">
              <h2 className="flex items-center gap-2 text-base font-extrabold">
                <ListChecks size={19} aria-hidden />
                Etapa 4 — Revisão antes de publicar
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
                  Sem fotos — volte à Etapa 3 para adicionar (a primeira vira a capa).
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
                    {partNumber || "—"}
                    {oem ? (
                      <span className="text-xs font-semibold text-[var(--dim)]"> ({oem})</span>
                    ) : null}
                  </dd>
                </div>
                <div className="flex gap-2">
                  <dt className="w-28 shrink-0 font-bold text-[var(--dim)]">Preço</dt>
                  <dd className="flex-1">
                    <strong>{finalPriceValue != null ? brl.format(finalPriceValue) : "—"}</strong>
                    {premiumFee != null ? (
                      <span className="block text-xs text-[var(--dim)]">
                        Tarifa Premium (17%): {brl.format(premiumFee)} · você recebe{" "}
                        {brl.format((finalPriceValue ?? 0) - premiumFee)}
                      </span>
                    ) : null}
                  </dd>
                </div>
                <div className="flex gap-2">
                  <dt className="w-28 shrink-0 font-bold text-[var(--dim)]">Estoque</dt>
                  <dd className="flex-1">{stock || "—"}</dd>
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
                  entre o cabeçalho e o rodapé padrão — e você pode editar
                  tudo antes de publicar.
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

          {/* ================= ETAPA 5 — PUBLICADO ================= */}
          {step === 5 ? (
            <section aria-label="Etapa 5: Publicado" className="text-center">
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

          {/* ----- Navegação do fluxo ----- */}
          {step < 5 ? (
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
              {step < 4 ? (
                <button
                  type="button"
                  onClick={handleContinue}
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
          {isCatalog
            ? "Demonstração visual do fluxo: a busca de ficha usa o mock local da integração, nos mesmos formatos da API do Mercado Livre."
            : "Demonstração visual do fluxo: a consulta pelo código usa uma base de exemplo para mostrar como o cadastro curto vai funcionar, sem análise da foto."}
        </p>
      </main>
    </>
  );
}
