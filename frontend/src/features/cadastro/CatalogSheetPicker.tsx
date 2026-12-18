import { useState } from "react";
import { useMutation, useQuery } from "@tanstack/react-query";
import { AlertTriangle, BookOpenCheck, Loader2, Search, Trophy, X } from "lucide-react";
import { api } from "../../api/client";
import type {
  CatalogSheet,
  CatalogSheetSearchResponse,
} from "../../api/types";
import {
  AguardePopup,
  BodyPortal,
  ListPager,
  useLockPageScroll,
} from "../../components/shared";
import { photoSrc } from "../../lib/photos";
import { CATALOG_DISPUTE_POPUP_KEY } from "../tutorial/ScreenTutorial";

// Busca de ficha do catálogo do Mercado Livre (MVP 2026-12-17):
// produto novo ligado a uma ficha entra na disputa do destaque da
// página (buy box). Sem ficha, o anúncio segue avulso. Na primeira
// escolha, um popup explica a disputa em linguagem simples, com
// "não mostrar de novo" POR USUÁRIO, persistido no backend.

const POPUP_KEY = CATALOG_DISPUTE_POPUP_KEY;

export function CatalogSheetPicker(props: {
  storeId: string;
  initialQuery: string;
  pageSize: number;
  selected: CatalogSheet | null;
  onSelect: (sheet: CatalogSheet | null) => void;
}) {
  const [query, setQuery] = useState(props.initialQuery);
  const [submittedQuery, setSubmittedQuery] = useState("");
  const [page, setPage] = useState(0);
  const [results, setResults] =
    useState<CatalogSheetSearchResponse | null>(null);
  const [validationError, setValidationError] = useState<string | null>(null);
  const [searchError, setSearchError] = useState<string | null>(null);
  const [popupOpen, setPopupOpen] = useState(false);
  const [dontShowAgain, setDontShowAgain] = useState(false);
  const [rateLimitModalOpen, setRateLimitModalOpen] = useState(false);

  // Rate-limit notice: searches queue per store, so a slow answer
  // usually means the store hit its per-second limit and waited its
  // turn (the screen just gets slower, with the "Aguarde…" popup —
  // no error). Only when that repeats in the session (3 slow or
  // refused searches) do we open the modal suggesting support.
  function noteSlowSearch() {
    const key = `ml-rate-limit-hits:${props.storeId}`;
    try {
      const hits = Number(sessionStorage.getItem(key) ?? "0") + 1;
      sessionStorage.setItem(key, String(hits));
      if (hits >= 3) {
        sessionStorage.setItem(key, "0");
        setRateLimitModalOpen(true);
      }
    } catch {
      // Session storage unavailable: the notice just never opens.
    }
  }

  const preferenceQuery = useQuery({
    queryKey: ["preference", props.storeId, POPUP_KEY],
    queryFn: () => api.getPreference({ storeId: props.storeId, key: POPUP_KEY }),
  });

  const searchMutation = useMutation({
    mutationFn: async (args: { q: string; page: number }) => {
      const startedAt = performance.now();
      try {
        return await api.searchCatalogSheets({
          storeId: props.storeId,
          q: args.q,
          offset: args.page * props.pageSize,
          limit: props.pageSize,
        });
      } finally {
        // Waited in the store's queue: slower, but it answered.
        if (performance.now() - startedAt > 2500) noteSlowSearch();
      }
    },
    onSuccess: (data, args) => {
      setResults(data);
      setSubmittedQuery(args.q);
      setPage(args.page);
      setSearchError(null);
    },
    onError: (error) => {
      setResults(null);
      const message =
        error instanceof Error && error.message
          ? error.message
          : "Não foi possível buscar agora. Tente de novo.";
      setSearchError(message);
      if (message.includes("consultas simultâneas")) noteSlowSearch();
    },
  });

  function runSearch(nextPage = 0, rawQuery = query) {
    const hasWord = rawQuery
      .normalize("NFD")
      .replace(/[\u0300-\u036f]/g, "")
      .toLowerCase()
      .split(/[^a-z0-9]+/)
      .some((word) => word.length >= 3);
    if (!hasWord) {
      setResults(null);
      setSearchError(null);
      setValidationError(
        "Digite pelo menos uma palavra com 3 ou mais letras para buscar a ficha.",
      );
      return;
    }
    setValidationError(null);
    searchMutation.mutate({ q: rawQuery.trim(), page: nextPage });
  }

  const dismissMutation = useMutation({
    mutationFn: async () =>
      await api.setPreference({
        storeId: props.storeId,
        key: POPUP_KEY,
        value: "1",
      }),
  });

  function choose(sheet: CatalogSheet) {
    props.onSelect(sheet);
    if (preferenceQuery.data?.value !== "1") setPopupOpen(true);
  }

  function closePopup() {
    if (dontShowAgain) dismissMutation.mutate();
    setPopupOpen(false);
  }

  return (
    <div className="rounded-[var(--radius)] border border-dashed border-[var(--border)] p-3">
      <h3 className="flex items-center gap-2 text-sm font-extrabold">
        <BookOpenCheck size={17} aria-hidden className="text-[var(--dim)]" />
        Ficha do catálogo do Mercado Livre
      </h3>
      <p className="mt-1 text-sm text-[var(--dim)]">
        Se esta peça nova já tem ficha no catálogo, publique ligado nela:
        título, fotos e especificações vêm da ficha e seu anúncio entra
        na disputa do destaque da página. Sem ficha, segue como anúncio
        avulso — usado nunca entra em catálogo.
      </p>

      {props.selected ? (
        <div className="mt-3 flex items-start gap-3 rounded-lg border border-[var(--success-border)] bg-[var(--success-soft)] p-3 ">
          {photoSrc(props.selected.photo_key) ? (
            <img
              src={photoSrc(props.selected.photo_key) ?? ""}
              alt=""
              className="h-14 w-14 shrink-0 rounded-lg object-cover"
            />
          ) : null}
          <div className="min-w-0 flex-1">
            <p className="text-sm font-bold">{props.selected.title}</p>
            <p className="text-xs text-[var(--dim)]">
              {props.selected.attributes}
            </p>
            <p className="mt-1 flex items-center gap-1 text-xs font-bold text-[var(--success)] ">
              <Trophy size={13} aria-hidden />
              Vai publicar ligado à ficha e disputar o destaque. Você
              define preço, estoque e frete.
            </p>
          </div>
          <button
            type="button"
            onClick={() => props.onSelect(null)}
            className="shrink-0 rounded-full border border-[var(--border)] px-3 py-1.5 text-xs font-bold"
          >
            Publicar avulso
          </button>
        </div>
      ) : (
        <>
          <div className="mt-3 flex flex-col gap-2 min-[480px]:flex-row">
            <input
              value={query}
              onChange={(e) => {
                setQuery(e.target.value);
                setValidationError(null);
              }}
              placeholder="Ex.: amortecedor Monroe Onix, bateria Bosch 60"
              aria-invalid={validationError != null}
              aria-describedby={
                validationError ? "catalog-sheet-search-error" : undefined
              }
              className="min-w-0 flex-1 rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm"
              onKeyDown={(e) => {
                if (e.key === "Enter") {
                  e.preventDefault();
                  runSearch();
                }
              }}
            />
            <button
              type="button"
              disabled={searchMutation.isPending}
              onClick={() => runSearch()}
              className="flex min-h-11 shrink-0 items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
            >
              {searchMutation.isPending ? (
                <Loader2 size={15} aria-hidden className="animate-spin" />
              ) : (
                <Search size={15} aria-hidden />
              )}
              Buscar ficha
            </button>
          </div>
          {validationError ? (
            <p
              id="catalog-sheet-search-error"
              role="alert"
              className="mt-2 text-sm font-semibold text-[var(--danger)] "
            >
              {validationError}
            </p>
          ) : null}
          {searchError ? (
            <p
              role="alert"
              className="mt-2 text-sm font-semibold text-[var(--danger)] "
            >
              {searchError}
            </p>
          ) : null}
          {results != null ? (
            results.total === 0 ? (
              <p className="mt-3 text-sm text-[var(--dim)]">
                Nenhuma ficha encontrada para essa busca. Sem problema:
                o anúncio segue avulso, com título e fotos seus.
              </p>
            ) : (
              <>
                <div className="mt-3">
                  <ListPager
                    page={page}
                    pages={Math.max(
                      1,
                      Math.ceil(results.total / props.pageSize),
                    )}
                    total={results.total}
                    perPage={props.pageSize}
                    itemLabel="fichas encontradas"
                    ariaLabel="Páginas das fichas do catálogo"
                    onGoTo={(nextPage) =>
                      runSearch(nextPage, submittedQuery)
                    }
                  />
                  {results.total <= props.pageSize ? (
                    <p className="text-center text-xs text-[var(--dim)]">
                      {results.total}{" "}
                      {results.total === 1
                        ? "ficha encontrada"
                        : "fichas encontradas"}{" "}
                      · {props.pageSize} por página
                    </p>
                  ) : null}
                </div>
                <ul className="mt-3 flex flex-col gap-2">
                  {results.sheets.map((sheet) => (
                    <li
                      key={sheet.catalog_product_id}
                      className="flex items-start gap-3 rounded-lg border border-[var(--border)] p-3"
                    >
                      {photoSrc(sheet.photo_key) ? (
                        <img
                          src={photoSrc(sheet.photo_key) ?? ""}
                          alt=""
                          className="h-14 w-14 shrink-0 rounded-lg object-cover"
                        />
                      ) : null}
                      <div className="min-w-0 flex-1">
                        <p className="text-sm font-bold">{sheet.title}</p>
                        <p className="text-xs text-[var(--dim)]">
                          {sheet.attributes}
                          {sheet.part_number
                            ? ` · Nº da peça ${sheet.part_number}`
                            : ""}
                        </p>
                        <p className="mt-1 text-xs text-[var(--dim)]">
                          Confira lado, ano e versão antes de ligar — ficha
                          errada disputa a página do produto errado.
                        </p>
                      </div>
                      <button
                        type="button"
                        onClick={() => choose(sheet)}
                        className="shrink-0 rounded-[var(--radius)] bg-[var(--accent)] px-3 py-2 text-xs font-bold text-[var(--accent-ink)]"
                      >
                        Publicar nesta ficha
                      </button>
                    </li>
                  ))}
                </ul>
                <div className="mt-3">
                  <ListPager
                    page={page}
                    pages={Math.max(
                      1,
                      Math.ceil(results.total / props.pageSize),
                    )}
                    total={results.total}
                    perPage={props.pageSize}
                    itemLabel="fichas encontradas"
                    ariaLabel="Páginas das fichas do catálogo"
                    onGoTo={(nextPage) =>
                      runSearch(nextPage, submittedQuery)
                    }
                  />
                </div>
              </>
            )
          ) : null}
        </>
      )}

      {searchMutation.isPending ? <AguardePopup /> : null}

      {rateLimitModalOpen ? (
        <RateLimitNoticeModal
          onClose={() => setRateLimitModalOpen(false)}
        />
      ) : null}

      {popupOpen ? (
        <DisputeExplainerPopup
          dontShowAgain={dontShowAgain}
          onDontShowAgain={setDontShowAgain}
          onClose={closePopup}
        />
      ) : null}
    </div>
  );
}

function DisputeExplainerPopup(props: {
  dontShowAgain: boolean;
  onDontShowAgain: (value: boolean) => void;
  onClose: () => void;
}) {
  useLockPageScroll();
  return (
    <BodyPortal>
      <div
        className="fixed inset-0 z-50 flex items-end justify-center bg-black/55 p-0 sm:items-center sm:p-4"
        role="dialog"
        aria-modal="true"
        aria-label="Como funciona a disputa de preço do catálogo"
        onClick={(e) => {
          if (e.target === e.currentTarget) props.onClose();
        }}
      >
        <div className="tutorial-enter max-h-[92dvh] w-full max-w-md overflow-y-auto overscroll-contain rounded-t-3xl border border-[var(--border)] bg-[var(--surface)] p-5 pb-[max(1.25rem,env(safe-area-inset-bottom))] text-[var(--text)] shadow-2xl sm:rounded-[var(--radius)] sm:pb-5">
          <div className="flex items-start gap-3">
            <Trophy size={22} aria-hidden className="mt-0.5 shrink-0" />
            <h2 className="flex-1 text-base font-extrabold">
              Seu anúncio vai disputar o destaque da página
            </h2>
            <button
              type="button"
              onClick={props.onClose}
              aria-label="Fechar explicação"
              className="btn-icon flex h-11 w-11 shrink-0 items-center justify-center rounded-full border border-[var(--border)]"
            >
              <X size={15} aria-hidden />
            </button>
          </div>
          <div className="mt-3 flex flex-col gap-2 text-sm leading-relaxed text-[var(--dim)]">
            <p>
              Na ficha do catálogo, todos os vendedores da mesma peça
              aparecem numa página só — e um deles ganha o destaque, que
              é quem vende primeiro.
            </p>
            <p>
              Não é só preço: frete grátis, envio Full, reputação e
              parcelamento também contam. O sistema acompanha a disputa
              por você na <strong>Análise de preços</strong>: mostra se
              você está ganhando, qual é o preço pra ganhar e o que está
              faltando.
            </p>
            <p>
              Peça usada não entra nessa disputa — ela é única e vende
              pelo próprio anúncio. Para usado, o sistema observa
              visitas, perguntas e vendas e avisa quando o preço parece
              alto.
            </p>
          </div>
          <label className="mt-4 flex min-h-11 cursor-pointer items-center gap-2.5 text-sm font-bold">
            <input
              type="checkbox"
              checked={props.dontShowAgain}
              onChange={(e) => props.onDontShowAgain(e.target.checked)}
              className="h-5 w-5 shrink-0 accent-[var(--accent)]"
            />
            Não mostrar de novo para mim
          </label>
          <button
            type="button"
            onClick={props.onClose}
            className="mt-2 min-h-12 w-full rounded-[var(--radius)] bg-[var(--accent)] px-4 py-3 text-base font-extrabold text-[var(--accent-ink)]"
          >
            Entendi
          </button>
        </div>
      </div>
    </BodyPortal>
  );
}

function RateLimitNoticeModal(props: { onClose: () => void }) {
  useLockPageScroll();
  return (
    <BodyPortal>
      <div
        className="fixed inset-0 z-50 flex items-end justify-center bg-black/55 p-0 sm:items-center sm:p-4"
        role="dialog"
        aria-modal="true"
        aria-label="Muitas consultas simultâneas ao Mercado Livre"
        onClick={(e) => {
          if (e.target === e.currentTarget) props.onClose();
        }}
      >
        <div className="tutorial-enter max-h-[92dvh] w-full max-w-md overflow-y-auto overscroll-contain rounded-t-3xl border border-[var(--border)] bg-[var(--surface)] p-5 pb-[max(1.25rem,env(safe-area-inset-bottom))] text-[var(--text)] shadow-2xl sm:rounded-[var(--radius)] sm:pb-5">
          <div className="flex items-start gap-3">
            <AlertTriangle size={22} aria-hidden className="mt-0.5 shrink-0" />
            <h2 className="flex-1 text-base font-extrabold">
              Muitas consultas simultâneas
            </h2>
            <button
              type="button"
              onClick={props.onClose}
              aria-label="Fechar aviso"
              className="btn-icon flex h-11 w-11 shrink-0 items-center justify-center rounded-full border border-[var(--border)]"
            >
              <X size={15} aria-hidden />
            </button>
          </div>
          <div className="mt-3 flex flex-col gap-2 text-sm leading-relaxed text-[var(--dim)]">
            <p>
              Sua loja está fazendo muitas consultas ao Mercado Livre ao
              mesmo tempo e atingiu o limite de consultas por segundo.
              Por isso algumas telas estão demorando mais para responder
              — as consultas entram numa fila e são atendidas na ordem.
            </p>
            <p>
              Se isso continuar acontecendo, fale com o{" "}
              <strong>suporte</strong> para validar se dá para subir o
              limite da sua loja ou trocar de plano.
            </p>
          </div>
          <button
            type="button"
            onClick={props.onClose}
            className="mt-2 min-h-12 w-full rounded-[var(--radius)] bg-[var(--accent)] px-4 py-3 text-base font-extrabold text-[var(--accent-ink)]"
          >
            Entendi
          </button>
        </div>
      </div>
    </BodyPortal>
  );
}
