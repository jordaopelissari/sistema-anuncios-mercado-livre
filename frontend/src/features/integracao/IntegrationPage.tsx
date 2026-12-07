// Integration & environment: the isMockEnabled switch, the real
// backend's endpoint and the Bearer + antiforgery dialogue.
//
// The config itself lives on the SERVER (getIntegration /
// updateIntegration) — the front-end is an insecure environment, so it
// only displays the mode and gates the mock screens; every validation
// happens server-side. In the exported (.NET) system these are the
// `isMockEnabled` and `apiEndpoint` environment variables: with the
// mock ON everything runs on the built-in mock; OFF, the mock data
// screens stop and the calls go to the configured endpoint, each one
// carrying Authorization: Bearer <login token> plus the antiforgery
// token (X-XSRF-TOKEN) that the page requests on open and revalidates
// — a token that is never saved in the browser, so an XSS finds no
// stored token to steal.

import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  AlertTriangle,
  ArrowLeft,
  Braces,
  Check,
  Copy,
  Download,
  FileJson,
  ImageDown,
  KeyRound,
  Loader2,
  LogOut,
  Server,
  ShieldCheck,
  Upload,
} from "lucide-react";
import { api, type ApiResponse } from "../../api/client";
import { FIELDS } from "../../lib/app-helpers";


type Integration = ApiResponse<typeof api, "getIntegration">;
type Handshake = ApiResponse<typeof api, "integrationHandshake">;
type HandshakeStep = Handshake["steps"][number];

export function endpointHost(endpoint: string | null): string | null {
  if (!endpoint) return null;
  try {
    return new URL(endpoint).host;
  } catch {
    return endpoint;
  }
}

// Session cache for assets the BACKEND sends (real mode): in the real
// deployment the front never pushes files — the backend serves the
// images (the banner logo is the example) and the front loads each one
// ONCE per session and keeps it in the browser's cache, instead of
// fetching it again on every screen. Preloading here is what fills
// that cache; the <img> tags then render from it. (Mock mode keeps the
// flow it has today and does not use this.)
const sessionPreloadedAssets = new Set<string>();

export function preloadSessionImage(url: string | null | undefined): void {
  if (!url || sessionPreloadedAssets.has(url)) return;
  sessionPreloadedAssets.add(url);
  const img = new Image();
  img.src = url;
}

// Small mode label shown in the logged-in area: the user always sees
// whether he is looking at the mock or at the real backend.
export function IntegrationBadge(props: {
  mockEnabled: boolean;
  apiEndpoint: string | null;
}) {
  if (props.mockEnabled) {
    return (
      <span className="inline-flex items-center gap-1.5 rounded-full bg-amber-400/20 px-2.5 py-1 text-xs font-bold text-amber-200">
        <Server size={13} aria-hidden />
        Mock ativo · isMockEnabled
      </span>
    );
  }
  return (
    <span className="inline-flex items-center gap-1.5 rounded-full bg-emerald-400/20 px-2.5 py-1 text-xs font-bold text-emerald-200">
      <Server size={13} aria-hidden />
      Backend real · {endpointHost(props.apiEndpoint) ?? "sem endpoint"}
    </span>
  );
}

const STEP_STATUS_STYLE: Record<
  HandshakeStep["status"],
  { label: string; className: string }
> = {
  ok: {
    label: "OK",
    className:
      "bg-emerald-100 text-emerald-800 dark:bg-emerald-950 dark:text-emerald-200",
  },
  mock: {
    label: "Mock",
    className:
      "bg-amber-100 text-amber-900 dark:bg-amber-950 dark:text-amber-200",
  },
  falhou: {
    label: "Falhou",
    className: "bg-red-100 text-red-800 dark:bg-red-950 dark:text-red-200",
  },
  pulado: {
    label: "Pulado",
    className: "bg-zinc-200 text-zinc-700 dark:bg-zinc-800 dark:text-zinc-300",
  },
};

function HandshakeSteps(props: { steps: HandshakeStep[] }) {
  return (
    <ol className="mt-3 flex flex-col gap-2">
      {props.steps.map((step, i) => {
        const style = STEP_STATUS_STYLE[step.status];
        return (
          <li
            key={step.key}
            className="flex items-start gap-3 rounded-lg bg-[var(--bg)] px-3 py-2.5"
          >
            <span className="mt-0.5 flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-[var(--surface)] text-xs font-extrabold">
              {i + 1}
            </span>
            <div className="min-w-0 flex-1">
              <p className="flex flex-wrap items-center gap-2 text-sm font-bold">
                {step.label}
                <span
                  className={`rounded-full px-2 py-0.5 text-[11px] font-bold ${style.className}`}
                >
                  {style.label}
                </span>
              </p>
              <p className="mt-0.5 text-xs leading-relaxed text-[var(--dim)]">
                {step.detail}
              </p>
            </div>
          </li>
        );
      })}
    </ol>
  );
}

type MockDocumentResponse = ApiResponse<typeof api, "getMockDocument">;

// The mock's save file, on screen: behind its fictitious endpoint the
// mock saves EVERYTHING in one JSON text — settings, stores, users,
// ads — and the images travel inside that same text as base64. The
// admin can read the current file, download it as mock.json, and
// restore the whole mock by importing a document back.
function MockJsonSection() {
  const queryClient = useQueryClient();
  const [doc, setDoc] = useState<MockDocumentResponse | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [copied, setCopied] = useState(false);
  const [importText, setImportText] = useState("");
  const [confirming, setConfirming] = useState(false);
  const [importError, setImportError] = useState<string | null>(null);
  const [importedNote, setImportedNote] = useState<string | null>(null);

  const loadMutation = useMutation({
    mutationFn: async () => await api.getMockDocument({}),
    onSuccess: (data) => {
      setDoc(data);
      setLoadError(null);
    },
    onError: (error) => {
      setLoadError(
        error instanceof Error
          ? error.message
          : "Não foi possível carregar o JSON do mock.",
      );
    },
  });

  const importMutation = useMutation({
    mutationFn: async () =>
      await api.importMockDocument({ json: importText }),
    onSuccess: (data) => {
      setConfirming(false);
      setImportError(null);
      setImportedNote(
        `JSON importado e salvo: ${data.contagens.lojas} lojas, ${data.contagens.usuarios} usuários, ${data.contagens.credenciais} credenciais (hashes de senha), ${data.contagens.anuncios} anúncios, ${data.contagens.solicitacoes} solicitações, ${data.contagens.catalogos} itens de catálogo e ${data.contagens.imagens_base64} imagem(ns) em base64. Todo o estado anterior foi substituído pelo documento.`,
      );
      setDoc(null);
      queryClient.invalidateQueries();
    },
    onError: (error) => {
      setConfirming(false);
      setImportError(
        error instanceof Error
          ? error.message
          : "Não foi possível importar o JSON.",
      );
    },
  });

  const downloadDoc = () => {
    if (!doc) return;
    const blob = new Blob([doc.json], { type: "application/json" });
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = "mock.json";
    a.click();
    URL.revokeObjectURL(url);
  };

  const copyDoc = async () => {
    if (!doc) return;
    try {
      await navigator.clipboard.writeText(doc.json);
      setCopied(true);
    } catch {
      setCopied(false);
    }
  };

  const textareaClass =
    "w-full rounded-lg border border-[var(--border)] bg-[var(--bg)] px-3 py-2 font-mono text-xs leading-relaxed";

  return (
    <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
      <h2 className="flex items-center gap-1.5 text-base font-extrabold">
        <FileJson size={17} aria-hidden />O mock salva tudo em JSON (modo
        texto)
      </h2>
      <p className="mt-1.5 text-sm leading-relaxed text-[var(--dim)]">
        Atrás do endpoint fictício do mock não há banco de dados:{" "}
        <strong className="text-[var(--text)]">
          um único documento JSON em texto
        </strong>{" "}
        guarda tudo — configurações, lojas, usuários com as flags de
        liberação, as{" "}
        <strong className="text-[var(--text)]">
          credenciais de cada usuário (só o hash da senha — a senha em
          si não fica guardada em lugar nenhum)
        </strong>
        , solicitações de credencial, anúncios, os catálogos de
        referência (anúncios de exemplo, itens da análise de preços e a
        base da consulta por SKU/código de barras) e os padrões
        embutidos da ferramenta. Nada disso fica chapado no código:
        criar, editar ou remover qualquer coisa — anúncio, usuário,
        liberação, senha — reescreve este documento, e importar um
        documento substitui tudo, inclusive os hashes (é assim que uma
        senha entra ou sai do mock).{" "}
        <strong className="text-[var(--text)]">
          As imagens também vão em texto:
        </strong>{" "}
        cada logo personalizado de banner fica dentro do próprio JSON,
        em <code className="font-mono font-bold text-[var(--text)]">base64</code>,
        no campo{" "}
        <code className="font-mono font-bold text-[var(--text)]">
          imagens.logos_personalizados
        </code>
        . No sistema exportado, esse documento é o arquivo{" "}
        <code className="font-mono font-bold text-[var(--text)]">
          mock.json
        </code>{" "}
        do servidor fictício em localhost — salvar é escrever o texto,
        carregar é ler o texto.
      </p>

      <div className="mt-3.5 flex flex-wrap items-center gap-2.5">
        <button
          type="button"
          disabled={loadMutation.isPending}
          onClick={() => loadMutation.mutate()}
          className="flex items-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
        >
          {loadMutation.isPending ? (
            <Loader2 size={15} aria-hidden className="animate-spin" />
          ) : (
            <Braces size={15} aria-hidden />
          )}
          {loadMutation.isPending
            ? "Carregando…"
            : doc
              ? "Recarregar o JSON salvo"
              : "Ver o JSON salvo do mock"}
        </button>
        {doc ? (
          <>
            <button
              type="button"
              onClick={downloadDoc}
              className="flex items-center gap-2 rounded-[var(--radius)] border border-[var(--border)] px-4 py-2.5 text-sm font-bold"
            >
              <Download size={15} aria-hidden />
              Baixar mock.json
            </button>
            <button
              type="button"
              onClick={copyDoc}
              className="flex items-center gap-2 rounded-[var(--radius)] border border-[var(--border)] px-4 py-2.5 text-sm font-bold"
            >
              <Copy size={15} aria-hidden />
              {copied ? "Copiado!" : "Copiar o JSON"}
            </button>
          </>
        ) : null}
      </div>
      {loadError ? (
        <p className="mt-2 text-sm text-red-600">{loadError}</p>
      ) : null}

      {doc ? (
        <div className="mt-3">
          <p className="text-xs leading-relaxed text-[var(--dim)]">
            Atualizado em{" "}
            <strong className="text-[var(--text)]">
              {new Date(doc.atualizado_em).toLocaleString("pt-BR")}
            </strong>{" "}
            · {(doc.tamanho_bytes / 1024).toFixed(1).replace(".", ",")} KB
            de texto · {doc.contagens.lojas} lojas ·{" "}
            {doc.contagens.usuarios} usuários · {doc.contagens.credenciais}{" "}
            credenciais · {doc.contagens.anuncios} anúncios ·{" "}
            {doc.contagens.solicitacoes} solicitações ·{" "}
            {doc.contagens.catalogos} itens de catálogo ·{" "}
            {doc.contagens.imagens_base64} imagem(ns) em base64 · base URL
            do mock:{" "}
            <span className="font-mono font-bold text-[var(--text)]">
              {doc.base_url_mock}
            </span>
          </p>
          <label htmlFor="mock-json-view" className="sr-only">
            JSON salvo do mock
          </label>
          <textarea
            id="mock-json-view"
            readOnly
            rows={14}
            value={doc.json}
            className={`${textareaClass} mt-2`}
          />
        </div>
      ) : null}

      <div className="mt-5 border-t border-[var(--border)] pt-4">
        <h3 className="flex items-center gap-1.5 text-sm font-extrabold">
          <Upload size={15} aria-hidden />
          Restaurar o mock a partir de um JSON
        </h3>
        <p className="mt-1 text-xs leading-relaxed text-[var(--dim)]">
          Cole aqui um documento no mesmo formato (um{" "}
          <code className="font-mono font-bold text-[var(--text)]">
            mock.json
          </code>{" "}
          baixado antes, por exemplo): importar{" "}
          <strong className="text-[var(--text)]">
            substitui tudo
          </strong>{" "}
          — lojas, usuários, credenciais (hashes), anúncios,
          configurações e catálogos — e as imagens em base64 voltam a
          ser os logos dos banners. Não é uma mistura com o estado
          atual.
        </p>
        <label htmlFor="mock-json-import" className="sr-only">
          JSON para importar
        </label>
        <textarea
          id="mock-json-import"
          {...FIELDS.importMockDocument.json}
          rows={6}
          value={importText}
          onChange={(e) => {
            setImportText(e.target.value);
            setConfirming(false);
            setImportedNote(null);
          }}
          placeholder='{"versao": 1, "lojas": [...], "usuarios": [...], "anuncios": [...], "imagens": {"logos_personalizados": {...}}}'
          className={`${textareaClass} mt-2`}
        />
        {importError ? (
          <p className="mt-2 text-sm text-red-600">{importError}</p>
        ) : null}
        {importedNote ? (
          <p className="mt-2 text-sm font-semibold text-emerald-600 dark:text-emerald-400">
            {importedNote}
          </p>
        ) : null}
        <div className="mt-2.5 flex flex-wrap items-center gap-3">
          {!confirming ? (
            <button
              type="button"
              disabled={!importText.trim() || importMutation.isPending}
              onClick={() => setConfirming(true)}
              className="rounded-[var(--radius)] border border-[var(--border)] px-4 py-2.5 text-sm font-bold disabled:opacity-60"
            >
              Importar e substituir tudo
            </button>
          ) : (
            <>
              <button
                type="button"
                disabled={importMutation.isPending}
                onClick={() => importMutation.mutate()}
                className="flex items-center gap-2 rounded-[var(--radius)] bg-red-600 px-4 py-2.5 text-sm font-bold text-white disabled:opacity-60"
              >
                {importMutation.isPending ? (
                  <Loader2 size={15} aria-hidden className="animate-spin" />
                ) : (
                  <AlertTriangle size={15} aria-hidden />
                )}
                {importMutation.isPending
                  ? "Importando…"
                  : "Confirmar: substituir todo o mock"}
              </button>
              <button
                type="button"
                disabled={importMutation.isPending}
                onClick={() => setConfirming(false)}
                className="rounded-[var(--radius)] border border-[var(--border)] px-4 py-2.5 text-sm font-bold disabled:opacity-60"
              >
                Cancelar
              </button>
            </>
          )}
        </div>
      </div>
    </section>
  );
}

// The platform admin's environment screen: the isMockEnabled switch,
// the apiEndpoint field and the dialogue test.
export function AdminIntegrationPage(props: { onBack: () => void }) {
  const queryClient = useQueryClient();
  const integrationQuery = useQuery({
    queryKey: ["integration"],
    queryFn: () => api.getIntegration({}),
  });
  const integration: Integration = integrationQuery.data ?? {
    mock_enabled: true,
    api_endpoint: null,
    mock_endpoint: "http://localhost:5057",
    base_url: "http://localhost:5057",
  };
  const [endpoint, setEndpoint] = useState<string | null>(null);
  const [mockEndpointInput, setMockEndpointInput] = useState<string | null>(
    null,
  );
  const [savedNote, setSavedNote] = useState(false);
  const [saveError, setSaveError] = useState<string | null>(null);
  const endpointValue = endpoint ?? integration.api_endpoint ?? "";
  const mockEndpointValue =
    mockEndpointInput ?? integration.mock_endpoint ?? "";

  const saveMutation = useMutation({
    mutationFn: async (vars: {
      mockEnabled?: boolean;
      apiEndpoint?: string | null;
      mockEndpoint?: string | null;
    }) => await api.updateIntegration(vars),
    onSuccess: () => {
      setSavedNote(true);
      setSaveError(null);
      queryClient.invalidateQueries({ queryKey: ["integration"] });
    },
    onError: (error) => {
      setSavedNote(false);
      setSaveError(
        error instanceof Error ? error.message : "Não foi possível salvar.",
      );
    },
  });

  const handshakeMutation = useMutation({
    mutationFn: async () => await api.integrationHandshake({}),
    onError: () => {},
  });
  const handshake = handshakeMutation.data;

  const inputClass =
    "w-full rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm";
  const labelClass =
    "block text-xs font-bold tracking-wide uppercase text-[var(--dim)]";

  return (
    <>
      <div className="bg-[var(--header-bg)] text-[var(--header-text)]">
        <div className="mx-auto w-full max-w-5xl px-4 pt-safe pb-5">
          <div className="mt-4 flex items-center gap-3">
            <button
              type="button"
              onClick={props.onBack}
              aria-label="Voltar às contas"
              className="flex shrink-0 items-center gap-1.5 rounded-full border border-white/25 px-3 py-2 text-sm font-bold"
            >
              <ArrowLeft size={16} aria-hidden />
              Contas
            </button>
            <div className="min-w-0 flex-1">
              <h1 className="truncate text-lg leading-tight font-extrabold">
                Integração e ambiente
              </h1>
              <p className="truncate text-xs opacity-70">
                O interruptor do mock, o endpoint real e o diálogo de
                tokens.
              </p>
            </div>
          </div>
        </div>
      </div>

      <main className="mx-auto w-full max-w-5xl px-4 pt-5 pb-10">
        <div className="mx-auto flex w-full max-w-2xl flex-col gap-4">
          <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
            <h2 className="flex items-center gap-1.5 text-base font-extrabold">
              <Server size={17} aria-hidden />
              Ambiente
            </h2>
            <p className="mt-1.5 text-sm leading-relaxed text-[var(--dim)]">
              É a variável de ambiente{" "}
              <code className="font-mono font-bold text-[var(--text)]">
                isMockEnabled
              </code>{" "}
              do sistema exportado, guardada no servidor: o front é um
              ambiente inseguro, então ele só lê e mostra o modo — quem
              valida tudo é o backend. O mock é um{" "}
              <strong className="text-[var(--text)]">
                endpoint fictício
              </strong>{" "}
              com a sua própria base URL: trocar de mock para real (e
              voltar) é <strong className="text-[var(--text)]">só trocar
              a base URL</strong> para onde as chamadas apontam — o resto
              do sistema não muda.
            </p>

            <div className="mt-4 rounded-lg border border-[var(--border)] bg-[var(--bg)] px-3 py-3">
              <p className="text-xs font-bold tracking-wide uppercase text-[var(--dim)]">
                Base URL em uso agora
              </p>
              <p className="mt-1 font-mono text-sm font-bold break-all">
                {integration.base_url ?? "nenhuma configurada"}
              </p>
              <p className="mt-0.5 text-xs leading-relaxed text-[var(--dim)]">
                {integration.mock_enabled
                  ? "É a base URL do endpoint fictício do mock — todas as chamadas vão para ela."
                  : "É a base URL do backend real — todas as chamadas vão para ela."}
              </p>
            </div>

            <div className="mt-4 flex items-center justify-between gap-3 rounded-lg bg-[var(--bg)] px-3 py-3">
              <div className="min-w-0">
                <p className="text-sm font-bold">
                  isMockEnabled — rodar com o mock
                </p>
                <p className="mt-0.5 text-xs leading-relaxed text-[var(--dim)]">
                  {integration.mock_enabled
                    ? "Ligado: as chamadas apontam para a base URL do mock (o endpoint fictício, em localhost) — dados, validações, imagens e permissões são os do mock, e as telas mostram o selo “Mock ativo”."
                    : "Desligado: as chamadas apontam para a base URL do backend real e as telas de dados do mock param (o pessoal das contas vê o aviso de modo real)."}
                </p>
              </div>
              <button
                type="button"
                role="switch"
                aria-checked={integration.mock_enabled}
                aria-label="Ligar ou desligar o mock (isMockEnabled)"
                disabled={saveMutation.isPending}
                onClick={() => {
                  setSavedNote(false);
                  saveMutation.mutate({
                    mockEnabled: !integration.mock_enabled,
                  });
                }}
                className={`relative h-8 w-14 shrink-0 rounded-full transition-colors disabled:opacity-60 ${
                  integration.mock_enabled
                    ? "bg-emerald-500"
                    : "bg-zinc-400 dark:bg-zinc-600"
                }`}
              >
                <span
                  aria-hidden
                  className={`absolute top-1 h-6 w-6 rounded-full bg-white shadow transition-all ${
                    integration.mock_enabled ? "left-7" : "left-1"
                  }`}
                />
              </button>
            </div>

            <div className="mt-4">
              <label htmlFor="integration-endpoint" className={labelClass}>
                Endpoint do backend real ·{" "}
                <span className="font-mono normal-case">apiEndpoint</span>
              </label>
              <input
                id="integration-endpoint"
                {...FIELDS.updateIntegration.apiEndpoint}
                type="url"
                inputMode="url"
                autoComplete="off"
                placeholder="https://api.suaempresa.com.br"
                value={endpointValue}
                onChange={(e) => {
                  setEndpoint(e.target.value);
                  setSavedNote(false);
                }}
                className={`${inputClass} mt-1`}
              />
              <p className="mt-1.5 text-xs leading-relaxed text-[var(--dim)]">
                Para onde as chamadas vão com o mock desligado: carregar
                imagens, validar, permissões — tudo passa por esse
                backend, chamada a chamada. Sem endpoint salvo, o modo
                real fica sem para onde ligar.
              </p>
              <div className="mt-2.5 flex items-center gap-3">
                <button
                  type="button"
                  disabled={saveMutation.isPending}
                  onClick={() => {
                    setSavedNote(false);
                    saveMutation.mutate({
                      apiEndpoint: endpointValue.trim() || null,
                    });
                  }}
                  className="rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
                >
                  {saveMutation.isPending ? "Salvando…" : "Salvar endpoint"}
                </button>
                {savedNote ? (
                  <p className="text-sm font-semibold text-emerald-600 dark:text-emerald-400">
                    Configuração salva.
                  </p>
                ) : null}
              </div>
              {saveError ? (
                <p className="mt-2 text-sm text-red-600">{saveError}</p>
              ) : null}
            </div>

            <div className="mt-4">
              <label htmlFor="integration-mock-endpoint" className={labelClass}>
                Endpoint fictício do mock ·{" "}
                <span className="font-mono normal-case">mockEndpoint</span>
              </label>
              <input
                id="integration-mock-endpoint"
                {...FIELDS.updateIntegration.mockEndpoint}
                type="url"
                inputMode="url"
                autoComplete="off"
                placeholder="http://localhost:5057"
                value={mockEndpointValue}
                onChange={(e) => {
                  setMockEndpointInput(e.target.value);
                  setSavedNote(false);
                }}
                className={`${inputClass} mt-1`}
              />
              <p className="mt-1.5 text-xs leading-relaxed text-[var(--dim)]">
                A base URL do mock: um endpoint fictício, normalmente
                rodando em localhost no sistema exportado. Com o mock
                ligado, é para cá que todas as chamadas vão — atrás desse
                endpoint, o mock salva tudo num único JSON em modo texto
                (seção abaixo). Deixar vazio volta ao padrão{" "}
                <code className="font-mono font-bold text-[var(--text)]">
                  http://localhost:5057
                </code>
                .
              </p>
              <div className="mt-2.5 flex items-center gap-3">
                <button
                  type="button"
                  disabled={saveMutation.isPending}
                  onClick={() => {
                    setSavedNote(false);
                    saveMutation.mutate({
                      mockEndpoint: mockEndpointValue.trim() || null,
                    });
                  }}
                  className="rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
                >
                  {saveMutation.isPending
                    ? "Salvando…"
                    : "Salvar endpoint do mock"}
                </button>
                {savedNote ? (
                  <p className="text-sm font-semibold text-emerald-600 dark:text-emerald-400">
                    Configuração salva.
                  </p>
                ) : null}
              </div>
            </div>
          </section>

          <MockJsonSection />

          <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
            <h2 className="flex items-center gap-1.5 text-base font-extrabold">
              <ShieldCheck size={17} aria-hidden />
              O diálogo: Bearer + antiforgery
            </h2>
            <p className="mt-1.5 text-sm leading-relaxed text-[var(--dim)]">
              Como o front conversa com o backend real, sem confiar no
              front:
            </p>
            <ul className="mt-2.5 flex flex-col gap-2 text-sm leading-relaxed">
              <li className="flex items-start gap-2">
                <KeyRound size={15} aria-hidden className="mt-0.5 shrink-0" />
                <span>
                  <strong>Na abertura da página</strong>, o token
                  antiforgery do .NET é pedido ao endpoint de abertura do
                  backend, que o devolve junto do revalidador (o cookie
                  antiforgery). Ele é <strong>revalidado</strong> antes
                  do uso — e <strong>nunca fica salvo no navegador</strong>{" "}
                  (nada de localStorage): sem token guardado, um XSS não
                  tem o que roubar.
                </span>
              </li>
              <li className="flex items-start gap-2">
                <Check size={15} aria-hidden className="mt-0.5 shrink-0" />
                <span>
                  <strong>O antiforgery é opcional:</strong> o backend
                  pode deixá-lo <strong>desabilitado</strong> (sem o
                  endpoint de abertura) ou responder{" "}
                  <strong>sempre o mesmo token</strong> — os dois jeitos
                  são aceitos pelo diálogo, que nesses casos segue só
                  com o Bearer, sem erro.
                </span>
              </li>
              <li className="flex items-start gap-2">
                <Check size={15} aria-hidden className="mt-0.5 shrink-0" />
                <span>
                  <strong>Em cada chamada</strong> vão juntos o{" "}
                  <code className="font-mono font-bold">
                    Authorization: Bearer &lt;token do login&gt;
                  </code>{" "}
                  — quem o usuário é — e o header antiforgery{" "}
                  <code className="font-mono font-bold">X-XSRF-TOKEN</code>{" "}
                  — a prova de que a requisição saiu da página do próprio
                  usuário, contra CSRF.
                </span>
              </li>
              <li className="flex items-start gap-2">
                <AlertTriangle
                  size={15}
                  aria-hidden
                  className="mt-0.5 shrink-0"
                />
                <span>
                  <strong>Toda funcionalidade é validada no servidor</strong>{" "}
                  — permissão, preço, identidade, tudo. O front só mostra;
                  se ele for adulterado, o backend continua não aceitando
                  o que o usuário não pode fazer.
                </span>
              </li>
              <li className="flex items-start gap-2">
                <ImageDown
                  size={15}
                  aria-hidden
                  className="mt-0.5 shrink-0"
                />
                <span>
                  <strong>Arquivos e imagens, no modo real, só descem:</strong>{" "}
                  o front <strong>não empurra arquivo nenhum</strong> — quem
                  envia é sempre o backend (o logo do banner é o exemplo),
                  e o front guarda cada imagem{" "}
                  <strong>em cache na sessão</strong>, carregada uma vez,
                  para não ficar buscando de novo a cada tela. No mock, o
                  envio de arquivos continua como está hoje.
                </span>
              </li>
            </ul>
            <div className="mt-3.5 flex items-center gap-3">
              <button
                type="button"
                disabled={handshakeMutation.isPending}
                onClick={() => handshakeMutation.mutate()}
                className="flex items-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
              >
                {handshakeMutation.isPending ? (
                  <Loader2 size={15} aria-hidden className="animate-spin" />
                ) : (
                  <ShieldCheck size={15} aria-hidden />
                )}
                {handshakeMutation.isPending
                  ? "Testando…"
                  : "Testar o diálogo"}
              </button>
              {handshake ? (
                <p className="text-xs text-[var(--dim)]">
                  Modo{" "}
                  <strong className="text-[var(--text)]">
                    {handshake.mode === "mock" ? "mock" : "real"}
                  </strong>{" "}
                  — resultado etapa a etapa:
                </p>
              ) : null}
            </div>
            {handshake ? <HandshakeSteps steps={handshake.steps} /> : null}
            {handshakeMutation.isError ? (
              <p className="mt-2 text-sm text-red-600">
                Não foi possível rodar o teste agora. Tente de novo.
              </p>
            ) : null}
          </section>
        </div>
      </main>
    </>
  );
}

// What a store user sees in place of the mock data screens while the
// mock is OFF: the workspace is waiting for the real backend.
export function RealModeNotice(props: {
  apiEndpoint: string | null;
  onOpenSettings: () => void;
  onLogout: () => void;
}) {
  const host = endpointHost(props.apiEndpoint);
  return (
    <>
      <div className="bg-[var(--header-bg)] text-[var(--header-text)]">
        <div className="mx-auto w-full max-w-5xl px-4 pt-safe pb-5">
          <div className="mt-4 flex items-center gap-3">
            <div className="min-w-0 flex-1">
              <h1 className="truncate text-lg leading-tight font-extrabold">
                Modo real ativo
              </h1>
              <p className="truncate text-xs opacity-70">
                O mock está desligado (isMockEnabled = false).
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
        </div>
      </div>
      <main>
        <div className="mx-auto w-full max-w-5xl px-4 pt-6 pb-10">
          <div className="mx-auto w-full max-w-2xl rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-5">
            <p className="flex items-start gap-2 text-sm leading-relaxed">
              <Server size={17} aria-hidden className="mt-0.5 shrink-0" />
              <span>
                Com o mock desligado, as telas de dados desta ferramenta{" "}
                <strong>não mostram os dados simulados</strong>: as
                chamadas — carregar imagens, validar, permissões, tudo —
                passam a ir para o backend real
                {host ? (
                  <>
                    {" "}
                    em <strong>{host}</strong>
                  </>
                ) : (
                  <> — e nenhum endpoint foi configurado ainda</>
                )}
                , com Bearer + antiforgery em cada requisição.
              </span>
            </p>
            <p className="mt-3 text-sm leading-relaxed text-[var(--dim)]">
              Quem liga ou desliga o mock e configura o endpoint é o
              administrador da ferramenta, na tela{" "}
              <strong className="text-[var(--text)]">
                Integração e ambiente
              </strong>
              . Se era só um teste, peça para ele religar o{" "}
              <code className="font-mono font-bold text-[var(--text)]">
                isMockEnabled
              </code>
              .
            </p>
            <button
              type="button"
              onClick={props.onOpenSettings}
              className="mt-4 rounded-[var(--radius)] border border-[var(--border)] px-4 py-2.5 text-sm font-bold"
            >
              Abrir as Configurações
            </button>
          </div>
        </div>
      </main>
    </>
  );
}
