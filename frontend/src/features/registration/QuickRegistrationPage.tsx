import { useEffect, useMemo, useRef, useState } from "react";
import { useMutation } from "@tanstack/react-query";
import { AlertTriangle, ArrowLeft, ArrowRight, BadgeCheck, Barcode, Camera, Check, ClipboardList, FileCode2, Hash, Images, ListChecks, Loader2, Lock, LogOut, PackageCheck, Search, ShieldCheck, Sparkles, Trophy, X } from "lucide-react";
import { api } from "../../api/client";
import { brl, type Ad, type Stage } from "../../components/shared";
import { AdHtmlPreview } from "../ads/AdHtmlPreview";
import { parsePriceInput, priceStockErrors } from "../ads/ad-helpers";
import { FIELDS, buildAdHtml, suggestedAdText, type AdTemplate, type LookupProduct } from "../../lib/app-helpers";
import { AdPhoto } from "../../components/AdPhoto";
import {
  SEED_PHOTOS,
  photoSrc,
  resolvePhotoSrc,
  seedPhotoLabel,
} from "../../lib/photos";
import { uploadStagedPhoto } from "../../lib/photo-upload";
import { CatalogSheetPicker } from "./CatalogSheetPicker";
import { ScreenTutorial } from "../tutorial/ScreenTutorial";
import type { CatalogSheet } from "../../api/types";

export function QuickRegistrationPage(props: {
  ad: Ad | null;
  storeId: string;
  mode: "sku" | "codigo_barras" | "catalog";
  catalogPageSize: number;
  adTemplate: AdTemplate;
  canPublish: boolean;
  onBack: () => void;
  onLogout: () => void;
  onSaved: () => void;
}) {
  const editing = props.ad;
  const isSku = props.mode === "sku";
  const isCatalog = props.mode === "catalog";
  const [step, setStep] = useState(1);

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

  const [title, setTitle] = useState(editing?.title ?? "");
  const [vehicle, setVehicle] = useState("");
  const [years, setYears] = useState("");
  const [side, setSide] = useState("Não se aplica");
  const [condition, setCondition] = useState("Novo");
  const [details, setDetails] = useState("");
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

  const [catalogSheet, setCatalogSheet] = useState<CatalogSheet | null>(null);

  type StagedPhoto = { id: string; src: string; label: string; exampleKey: string | null; file?: File | null };
  const [staged, setStaged] = useState<StagedPhoto[]>(() =>
    editing?.photo_key
      ? [
          {
            id: "existente",
            src: photoSrc(editing.photo_key) ?? "",
            label:
              seedPhotoLabel(editing.photo_key) ?? "Foto atual do anúncio",
            exampleKey: editing.photo_key,
          },
        ]
      : [],
  );
  const editingPhotoKey = editing?.photo_key ?? null;
  useEffect(() => {
    if (!editingPhotoKey) return;
    let cancelled = false;
    void resolvePhotoSrc(editingPhotoKey).then((src) => {
      if (cancelled || !src) return;
      setStaged((prev) =>
        prev.map((photo) =>
          photo.id === "existente" && !photo.src ? { ...photo, src } : photo,
        ),
      );
    });
    return () => {
      cancelled = true;
    };
  }, [editingPhotoKey]);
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
      file,
    }));
    setStaged((prev) => [...prev, ...next]);
  }

  async function addExamplePhoto(key: string) {
    const label = seedPhotoLabel(key);
    if (!label || staged.length >= 50) return;
    const src = await resolvePhotoSrc(key);
    if (!src) return;
    setStaged((prev) =>
      prev.length >= 50
        ? prev
        : [
            ...prev,
            { id: `ex-${key}-${prev.length}`, src, label, exampleKey: key },
          ],
    );
  }

  function removeStaged(id: string) {
    setStaged((prev) => prev.filter((p) => p.id !== id));
  }

  function handleSelectSheet(sheet: CatalogSheet | null) {
    setCatalogSheet(sheet);
    if (sheet) {
      setTitle(sheet.title);
      setCondition("Novo");
      if (sheet.part_number) setPartNumber(sheet.part_number);
      if (sheet.photo_key) {
        const key = sheet.photo_key;
        void resolvePhotoSrc(key).then((src) => {
          if (!src) return;
          setStaged((prev) =>
            prev.length > 0
              ? prev
              : [
                  {
                    id: "sheet",
                    src,
                    label:
                      seedPhotoLabel(key) ?? "Foto da ficha do catálogo",
                    exampleKey: key,
                  },
                ],
          );
        });
      }
    }
  }

  const lookupMutation = useMutation({
    mutationFn: async (value: string) =>
      await api.lookupByCode({ mode: props.mode === "catalog" ? "catalogo" : props.mode, code: value, storeId: props.storeId }),
    onSuccess: (data) => {
      if (data.found && data.product) {
        const p = data.product;
        setFoundProduct(p);
        setLookupState("found");
        setTitle(p.title);
        setVehicle(p.vehicle);
        setYears(p.years);
        setSide(p.side);
        setCondition(p.condition);
        setPartNumber(p.part_number);
        setOem(p.oem);
        setFinalPrice(String(p.price).replace(".", ","));
        setStock(String(p.stock));
        setSku(p.sku);
        setBarcode(p.barcode);

        if (p.photo_key) {
          const key = p.photo_key;
          void resolvePhotoSrc(key).then((src) => {
            if (!src) return;
            setStaged((prev) =>
              prev.length > 0
                ? prev
                : [
                    {
                      id: "lookup",
                      src,
                      label:
                        seedPhotoLabel(key) ??
                        "Foto do produto encontrado",
                      exampleKey: key,
                    },
                  ],
            );
          });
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

  const finalPriceValue = parsePriceInput(finalPrice);
  const premiumFee = finalPriceValue != null ? finalPriceValue * 0.17 : null;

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
      `Veículo: ${vehicle || "—"} ${years}`,
      `Lado: ${side} · Condição: ${condition}`,
      details ? `Detalhes: ${details}` : "",
      partNumber ? `Nº da peça: ${partNumber}` : "",
      "",
      "Vendedor Allef",
    ];
    return lines.filter((l) => l !== "").join("\n");
  }, [title, vehicle, years, side, condition, details, partNumber]);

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
          vehicle,
          years,
          side,
          condition,
          details,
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

  const [mlb, setMlb] = useState<string | null>(editing?.ml_id ?? null);
  const [publishStatus, setPublishStatus] = useState<string>("");
  const [saveError, setSaveError] = useState<string | null>(null);

  const saveMutation = useMutation({
    mutationFn: async () => {
      const uploadedPhotoKey = await uploadStagedPhoto(staged);
      const payload = {
        title: title.trim(),
        photoKey: uploadedPhotoKey ?? editing?.photo_key ?? null,
        price: finalPriceValue,
        stock: stock.trim() === "" ? null : Number(stock),
        sku: sku.trim() === "" ? null : sku.trim(),
        barcode: barcode.trim() === "" ? null : barcode.trim(),
        partNumber: partNumber.trim() === "" ? null : partNumber.trim(),
        oemCode: oem.trim() === "" ? null : oem.trim(),
        mlId: editing?.ml_id ?? "",
        stage: "revisao" as Stage,
        notes: notes.trim() === "" ? null : notes.trim(),
        condition: condition.toLowerCase(),
        catalogProductId: catalogSheet?.catalog_product_id ?? "",
        catalogListing: catalogSheet != null,
      };
      const adId = editing
        ? (await api.updateAd({ id: editing.id, ...payload }), editing.id)
        : (await api.createAd({ storeId: props.storeId, ...payload })).id;
      await api.setAdStage({ id: adId, stage: "publicado" });
      setPublishStatus("Publicação enviada ao Mercado Livre pela API. Aguardando confirmação…");
      for (let attempt = 0; attempt < 45; attempt++) {
        const ad = await api.getAd({ id: adId });
        if (ad.ml_id) setMlb(ad.ml_id);
        if (ad.ml_sync_status === "sincronizado" && ad.ml_id) {
          setPublishStatus("Anúncio publicado no Mercado Livre pela API.");
          return ad;
        }
        if (ad.ml_sync_status === "falhou")
          throw new Error(ad.ml_sync_message ?? "O Mercado Livre recusou a publicação.");
        await new Promise((resolve) => window.setTimeout(resolve, 2000));
      }
      setPublishStatus("Publicação registrada na fila do sistema; o Mercado Livre ainda não confirmou. Confira no painel em instantes.");
      return null;
    },
    onSuccess: () => setStep(5),
    onError: (error) =>
      setSaveError(error instanceof Error && error.message ? error.message : "Não foi possível publicar o anúncio. Confira os campos e tente de novo."),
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
    saveMutation.mutate();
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
                          ? "text-[var(--accent-strong)]"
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
                  Códigos de exemplo para testar:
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
                <div className="mt-4 rounded-lg border border-[var(--success-border)] bg-[var(--success-soft)] px-3 py-3 ">
                  <p className="flex items-center gap-1.5 text-sm font-bold text-[var(--success)] ">
                    <BadgeCheck size={16} aria-hidden />
                    Peça encontrada na consulta
                  </p>
                  <div className="mt-2 flex gap-3">
                    <AdPhoto
                      photoKey={foundProduct.photo_key}
                      alt={
                        seedPhotoLabel(foundProduct.photo_key) ??
                        "Foto do produto encontrado"
                      }
                      className="h-16 w-16 shrink-0 rounded-lg border border-[var(--border)] bg-white object-contain"
                    />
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
                <div className="mt-4 rounded-lg border border-[var(--warning-border)] bg-[var(--warning-soft)] px-3 py-3 ">
                  <p className="flex items-center gap-1.5 text-sm font-bold text-[var(--warning)] ">
                    <AlertTriangle size={16} aria-hidden />
                    Código não encontrado nesta consulta
                  </p>
                  <p className="mt-1 text-sm text-[var(--dim)]">
                    Sem problema: continue e preencha os dados manualmente na
                    Etapa 2 — o código digitado já fica guardado no anúncio.
                  </p>
                </div>
              ) : null}
            </section>
          ) : null}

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
                  <label htmlFor="q-vehicle" className={labelClass}>Veículo</label>
                  <input id="q-vehicle" value={vehicle} onChange={(e) => setVehicle(e.target.value)} className={`${inputClass} mt-1`} />
                </div>
                <div>
                  <label htmlFor="q-years" className={labelClass}>Anos</label>
                  <input id="q-years" value={years} onChange={(e) => setYears(e.target.value)} className={`${inputClass} mt-1`} />
                </div>
                <div>
                  <label htmlFor="q-side" className={labelClass}>Lado</label>
                  <select id="q-side" value={side} onChange={(e) => setSide(e.target.value)} className={`${inputClass} mt-1`}>
                    <option>Esquerdo</option>
                    <option>Direito</option>
                    <option>Par</option>
                    <option>Não se aplica</option>
                  </select>
                </div>
                <div>
                  <label htmlFor="q-condition" className={labelClass}>Condição</label>
                  <select id="q-condition" value={condition} onChange={(e) => setCondition(e.target.value)} className={`${inputClass} mt-1`}>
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
                  <label htmlFor="q-details" className={labelClass}>Detalhes</label>
                  <textarea id="q-details" value={details} onChange={(e) => setDetails(e.target.value)} rows={2} className={`${inputClass} mt-1`} />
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
                    <p className="mt-1 text-xs font-semibold text-[var(--danger)]">
                      {fieldErrors.price}
                    </p>
                  ) : null}
                </div>
                <div>
                  <label htmlFor="q-stock" className={labelClass}>Estoque</label>
                  <input id="q-stock" {...FIELDS.createAd.stock} type="number" min="1" value={stock} onChange={(e) => setStock(e.target.value)} placeholder="0" className={`${inputClass} mt-1`} />
                  {showFieldErrors && fieldErrors.stock ? (
                    <p className="mt-1 text-xs font-semibold text-[var(--danger)]">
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
                      {photo.src ? (
                        <img
                          src={photo.src}
                          alt={`Foto ${i + 1}: ${photo.label}`}
                          className="aspect-square w-full rounded-lg border border-[var(--border)] bg-white object-contain"
                        />
                      ) : (
                        <div
                          className="flex aspect-square w-full items-center justify-center rounded-lg border border-[var(--border)] bg-[var(--bg)] text-[var(--dim)]"
                          aria-hidden
                        >
                          <Loader2 size={20} className="animate-spin" />
                        </div>
                      )}
                      {i === 0 ? (
                        <span className="absolute top-1.5 left-1.5 rounded-full bg-[var(--text)] px-2 py-0.5 text-xs font-bold text-[var(--bg)]">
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
                    {SEED_PHOTOS.slice(0, 8).map((photo) => (
                      <button
                        key={photo.key}
                        type="button"
                        onClick={() => void addExamplePhoto(photo.key)}
                        aria-label={`Usar foto de exemplo: ${photo.label}`}
                        className="overflow-hidden rounded-lg border border-[var(--border)] bg-white"
                      >
                        <AdPhoto
                          photoKey={photo.key}
                          alt={photo.label}
                          className="aspect-square w-full object-contain"
                          fallback={
                            <span
                              className="flex aspect-square w-full items-center justify-center bg-[var(--bg)] text-[var(--dim)]"
                              aria-hidden
                            >
                              <Loader2 size={18} className="animate-spin" />
                            </span>
                          }
                        />
                      </button>
                    ))}
                  </div>
                </div>
              )}
            </section>
          ) : null}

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
                      {photo.src ? (
                        <img
                          src={photo.src}
                          alt={`Foto ${i + 1}: ${photo.label}`}
                          className="aspect-square w-full rounded-lg border border-[var(--border)] bg-white object-contain"
                        />
                      ) : (
                        <div
                          className="flex aspect-square w-full items-center justify-center rounded-lg border border-[var(--border)] bg-[var(--bg)] text-[var(--dim)]"
                          aria-hidden
                        >
                          <Loader2 size={20} className="animate-spin" />
                        </div>
                      )}
                      {i === 0 ? (
                        <span className="absolute top-1 left-1 rounded-full bg-[var(--text)] px-1.5 py-0.5 text-xs font-bold text-[var(--bg)]">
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
                  <dd className="flex-1">{vehicle ? `${vehicle} · ${years}` : "—"}</dd>
                </div>
                <div className="flex gap-2">
                  <dt className="w-28 shrink-0 font-bold text-[var(--dim)]">Lado / condição</dt>
                  <dd className="flex-1">{side} · {condition}</dd>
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
                      : "Gerar texto com IA"}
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
                      <span className="flex h-5 w-5 shrink-0 items-center justify-center rounded-full bg-[var(--success-soft)] text-[var(--success)] ">
                        <Check size={13} aria-hidden />
                      </span>
                      {item}
                    </li>
                  ))}
                </ul>
              </div>

              {saveError ? (
                <p className="mt-3 text-sm text-[var(--danger)]">{saveError}</p>
              ) : null}
            </section>
          ) : null}

          {step === 5 ? (
            <section aria-label="Etapa 5: Publicado" className="text-center">
              <span className="mx-auto flex h-14 w-14 items-center justify-center rounded-full bg-[var(--success-soft)] text-[var(--success)] ">
                <PackageCheck size={28} aria-hidden />
              </span>
              <h2 className="mt-3 text-lg font-extrabold">
                Anúncio na etapa Publicado
              </h2>
              <p className="mx-auto mt-1 max-w-md text-sm leading-relaxed text-[var(--dim)]">
{publishStatus || "Publicação enviada ao Mercado Livre pela API."}
              </p>
              <div className="mx-auto mt-4 flex max-w-sm flex-col gap-2 rounded-lg bg-[var(--bg)] px-4 py-3 text-left">
                <p className="flex items-center justify-between gap-2 text-sm">
                  <span className="font-bold text-[var(--dim)]">Nº do anúncio (MLB)</span>
                  <span className="font-mono font-extrabold">{mlb ?? "—"}</span>
                </p>
                <p className="flex items-center justify-between gap-2 text-sm">
                  <span className="font-bold text-[var(--dim)]">Status</span>
                  <span className="rounded-full bg-[var(--info)] px-2.5 py-0.5 text-xs font-extrabold text-white">
                    {mlb ? "Ativo" : "Aguardando confirmação"}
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
                  Sem permissão para publicar — o super usuário da conta libera nas Configurações
                </p>
              )}
            </div>
          ) : null}
        </div>
      </main>
      <ScreenTutorial
        storeId={props.storeId}
        tutorial={isCatalog ? "registration-catalog" : "registration-quick"}
      />
    </>
  );
}
