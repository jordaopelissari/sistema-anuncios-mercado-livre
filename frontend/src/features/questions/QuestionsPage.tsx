import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  ArrowLeft,
  CheckCircle2,
  History,
  ImageOff,
  Loader2,
  LogOut,
  MessageCircleQuestion,
  Send,
  Sparkles,
} from "lucide-react";
import { api } from "../../api/client";
import type { AnswerSuggestion, BuyerQuestion } from "../../api/types";
import {
  WaitPopup,
  ListPager,
  SkeletonRows,
  type PagerVia,
} from "../../components/shared";
import { photoSrc } from "../../lib/photos";
import { ScreenTutorial } from "../tutorial/ScreenTutorial";
import { LockedPlanCard } from "../plans/LockedPlanCard";

const PAGE_SIZE = 10;

export function QuestionsPage(props: {
  storeId: string;
  canAnswer: boolean;
  canUseSuggestion: boolean;
  plan: string;
  onBack: () => void;
  onLogout: () => void;
}) {
  const queryClient = useQueryClient();
  const [status, setStatus] = useState<"pending" | "answered" | "all">(
    "pending",
  );
  const [page, setPage] = useState(0);
  const [drafts, setDrafts] = useState<Record<string, string>>({});
  const [sources, setSources] = useState<Record<string, string>>({});
  const [suggestions, setSuggestions] = useState<
    Record<string, AnswerSuggestion>
  >({});
  const [historyFor, setHistoryFor] = useState<string | null>(null);
  const [notice, setNotice] = useState<string>("");

  const questionsQuery = useQuery({
    queryKey: ["questions", props.storeId, status, page],
    queryFn: () =>
      api.listQuestions({
        storeId: props.storeId,
        status,
        offset: page * PAGE_SIZE,
        limit: PAGE_SIZE,
      }),
    refetchInterval: (query) =>
      query.state.data?.questions.some(
        (q) => q.answer_sync_status === "pendente",
      )
        ? 3000
        : false,
  });

  const answerMutation = useMutation({
    mutationFn: async (question: BuyerQuestion) =>
      await api.answerQuestion({
        id: question.id,
        companyId: props.storeId,
        answerText: drafts[question.id] ?? "",
        source: sources[question.id] ?? "manual",
      }),
    onSuccess: () => {
      setNotice(
        "Resposta registrada na fila de envio ao Mercado Livre. " +
          "Ela sai de Pendentes assim que o Mercado Livre confirmar.",
      );
      queryClient.invalidateQueries({ queryKey: ["questions"] });
      queryClient.invalidateQueries({ queryKey: ["questions-pending"] });
    },
    onError: () =>
      setNotice("Não foi possível enviar a resposta. Tente de novo."),
  });

  const suggestionMutation = useMutation({
    mutationFn: async (question: BuyerQuestion) =>
      await api.suggestAnswer({ id: question.id, storeId: props.storeId }),
    onSuccess: (data, question) => {
      setSuggestions((prev) => ({ ...prev, [question.id]: data }));
      if (!data.human_only && data.suggestion) {
        setDrafts((prev) => ({ ...prev, [question.id]: data.suggestion }));
        setSources((prev) => ({ ...prev, [question.id]: "ai_suggestion" }));
      }
    },
    onError: () => setNotice("Não foi possível gerar a sugestão agora."),
  });

  const questions = questionsQuery.data?.questions ?? [];
  const total = questionsQuery.data?.total ?? 0;
  const pending = questionsQuery.data?.pending ?? 0;
  const pages = Math.max(1, Math.ceil(total / PAGE_SIZE));
  const safePage = Math.min(page, pages - 1);

  function switchStatus(next: "pending" | "answered" | "all") {
    setStatus(next);
    setPage(0);
  }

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
                Perguntas de compradores
              </h1>
              <p className="truncate text-xs opacity-70">
                {pending > 0
                  ? `${pending} pergunta(s) aguardando resposta — responder rápido ajuda a reputação e a venda.`
                  : "Nenhuma pergunta aguardando resposta."}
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
        </div>
      </div>

      <main className="mx-auto w-full max-w-5xl px-4 pt-5 pb-10">
        <div className="flex flex-col gap-4">
          <div
            className="grid grid-cols-3 gap-2"
            role="tablist"
            aria-label="Filtro de perguntas"
          >
            {(
              [
                { key: "pending", label: `Pendentes (${pending})` },
                { key: "answered", label: "Respondidas" },
                { key: "all", label: "Todas" },
              ] as const
            ).map((tab) => (
              <button
                key={tab.key}
                type="button"
                role="tab"
                aria-selected={status === tab.key}
                onClick={() => switchStatus(tab.key)}
                className={
                  status === tab.key
                    ? "min-h-12 rounded-[var(--radius)] bg-[var(--accent)] px-2 py-3 text-sm font-bold text-[var(--accent-ink)] sm:px-4 sm:text-base"
                    : "min-h-12 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-2 py-3 text-sm font-bold sm:px-4 sm:text-base"
                }
              >
                {tab.label}
              </button>
            ))}
          </div>

          {notice ? (
            <p className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-4 py-3 text-sm">
              {notice}
            </p>
          ) : null}

          <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
            {questionsQuery.isPending ? (
              <>
                <SkeletonRows count={5} framed={false} />
                <WaitPopup />
              </>
            ) : questions.length === 0 ? (
              <p className="flex items-center gap-2 text-sm text-[var(--dim)]">
                <CheckCircle2 size={17} aria-hidden />
                Nenhuma pergunta aqui.
              </p>
            ) : (
              <>
                <ListPager
                  page={safePage}
                  pages={pages}
                  total={total}
                  perPage={PAGE_SIZE}
                  itemLabel="perguntas"
                  ariaLabel="Paginação de perguntas"
                  onGoTo={(target: number, _via: PagerVia) =>
                    setPage(Math.max(0, Math.min(pages - 1, target)))
                  }
                />
                <div className="mt-3 flex flex-col gap-3">
                  {questions.map((question) => (
                    <QuestionCard
                      key={question.id}
                      storeId={props.storeId}
                      question={question}
                      canAnswer={props.canAnswer}
                      canUseSuggestion={props.canUseSuggestion}
                      plan={props.plan}
                      draft={drafts[question.id] ?? ""}
                      suggestion={suggestions[question.id]}
                      historyOpen={historyFor === question.id}
                      answering={answerMutation.isPending}
                      suggesting={suggestionMutation.isPending}
                      onDraft={(value) => {
                        setDrafts((prev) => ({
                          ...prev,
                          [question.id]: value,
                        }));
                        if ((sources[question.id] ?? "manual") !== "manual")
                          setSources((prev) => ({
                            ...prev,
                            [question.id]: "ai_suggestion",
                          }));
                      }}
                      onSuggest={() => suggestionMutation.mutate(question)}
                      onAnswer={() => answerMutation.mutate(question)}
                      onToggleHistory={() =>
                        setHistoryFor(
                          historyFor === question.id ? null : question.id,
                        )
                      }
                    />
                  ))}
                </div>
                <div className="mt-3">
                  <ListPager
                    page={safePage}
                    pages={pages}
                    total={total}
                    perPage={PAGE_SIZE}
                    itemLabel="perguntas"
                    ariaLabel="Paginação de perguntas"
                    onGoTo={(target: number, _via: PagerVia) =>
                      setPage(Math.max(0, Math.min(pages - 1, target)))
                    }
                  />
                </div>
              </>
            )}
            {questionsQuery.error ? (
              <p className="mt-2 text-sm text-[var(--danger)]">
                A consulta falhou. Tente de novo.
              </p>
            ) : null}
          </section>
        </div>
      </main>
      <ScreenTutorial storeId={props.storeId} tutorial="questions" />
    </>
  );
}

function QuestionCard(props: {
  storeId: string;
  question: BuyerQuestion;
  canAnswer: boolean;
  canUseSuggestion: boolean;
  plan: string;
  draft: string;
  suggestion?: AnswerSuggestion;
  historyOpen: boolean;
  answering: boolean;
  suggesting: boolean;
  onDraft: (value: string) => void;
  onSuggest: () => void;
  onAnswer: () => void;
  onToggleHistory: () => void;
}) {
  const { question } = props;
  const src = photoSrc(question.photo_key);
  const historyQuery = useQuery({
    queryKey: [
      "question-history",
      props.storeId,
      question.ad_id,
      question.buyer_username,
    ],
    queryFn: () =>
      api.questionHistory({
        storeId: props.storeId,
        adId: question.ad_id,
        buyer: question.buyer_username,
      }),
    enabled: props.historyOpen,
  });
  const history = (historyQuery.data?.questions ?? []).filter(
    (q) => q.id !== question.id,
  );

  return (
    <article
      className={
        question.status === "pending"
          ? "rounded-[var(--radius)] border-2 border-[var(--warning-border)]/70 p-3"
          : "rounded-[var(--radius)] border border-[var(--border)] p-3"
      }
    >
      <div className="flex gap-3">
        {src ? (
          <img
            src={src}
            alt=""
            className="h-14 w-14 shrink-0 rounded-lg object-cover"
          />
        ) : (
          <div className="flex h-14 w-14 shrink-0 items-center justify-center rounded-lg bg-[var(--surface)] text-[var(--dim)]">
            <ImageOff size={18} aria-hidden />
          </div>
        )}
        <div className="min-w-0 flex-1">
          <p className="truncate text-sm font-bold">{question.ad_title}</p>
          <p className="text-xs text-[var(--dim)]">
            {question.buyer_username} ·{" "}
            {new Date(question.created_at).toLocaleString("pt-BR")}
            {question.status === "pending" ? (
              <span className="ml-2 rounded-full bg-[var(--warning-soft)] px-2 py-0.5 font-bold text-[var(--warning)] ">
                {question.answer_sync_status === "pendente"
                  ? "Enviando resposta…"
                  : question.answer_sync_status === "falhou"
                    ? "Envio da resposta falhou"
                    : "Aguardando resposta"}
              </span>
            ) : (
              <span className="ml-2 rounded-full bg-[var(--success-soft)] px-2 py-0.5 font-bold text-[var(--success)] ">
                Respondida
              </span>
            )}
          </p>
          <p className="mt-2 flex gap-2 text-sm">
            <MessageCircleQuestion
              size={16}
              aria-hidden
              className="mt-0.5 shrink-0 text-[var(--dim)]"
            />
            {question.question_text}
          </p>
        </div>
      </div>

      {question.status === "pending" &&
      question.answer_sync_message ? (
        <p className="mt-2 text-xs text-[var(--dim)]">
          {question.answer_sync_message}
        </p>
      ) : null}
      {question.status === "answered" ? (
        <div className="mt-3 rounded-lg bg-[var(--surface)] p-3 text-sm">
          <p>{question.answer_text}</p>
          <p className="mt-1 text-xs text-[var(--dim)]">
            Respondido por {question.answered_by}
            {question.answer_source === "ai_suggestion"
              ? " (sugestão da IA aprovada por pessoa)"
              : ""}
            {question.answered_at
              ? ` · ${new Date(question.answered_at).toLocaleString("pt-BR")}`
              : ""}
          </p>
        </div>
      ) : (
        <div className="mt-3 flex flex-col gap-2">
          {props.suggestion ? (
            <p className="rounded-lg border border-dashed border-[var(--border)] p-3 text-xs text-[var(--dim)]">
              {props.suggestion.human_only
                ? props.suggestion.note
                : `Sugestão gerada (confiança ${Math.round(
                    props.suggestion.confidence * 100,
                  )}%). ${props.suggestion.note} Nada é enviado sem você aprovar.`}
            </p>
          ) : null}
          <textarea
            value={props.draft}
            onChange={(e) => props.onDraft(e.target.value)}
            disabled={!props.canAnswer}
            rows={3}
            placeholder="Escreva a resposta — ela é pública e não pode ser editada depois de enviada."
            className="w-full rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm disabled:opacity-60"
          />
          <div className="flex flex-wrap gap-2">
            {props.canUseSuggestion ? (
              <button
                type="button"
                disabled={props.suggesting}
                onClick={props.onSuggest}
                className="flex items-center gap-2 rounded-[var(--radius)] border border-[var(--border)] px-4 py-2.5 text-sm font-bold disabled:opacity-60"
              >
                {props.suggesting ? (
                  <Loader2 size={15} aria-hidden className="animate-spin" />
                ) : (
                  <Sparkles size={15} aria-hidden />
                )}
                Sugerir resposta (IA)
              </button>
            ) : props.plan !== "complete" ? (
              <LockedPlanCard
                compact
                title="Sugerir resposta (IA)"
                text="A IA monta a resposta e você aprova."
                plan={props.plan}
                requiredPlan="complete"
              />
            ) : null}
            {props.canAnswer ? (
              <button
                type="button"
                disabled={props.answering || props.draft.trim().length === 0}
                onClick={props.onAnswer}
                className="flex items-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
              >
                <Send size={15} aria-hidden />
                Aprovar e enviar resposta
              </button>
            ) : (
              <p className="text-xs text-[var(--dim)]">
                Sem liberação para responder perguntas.
              </p>
            )}
            <button
              type="button"
              onClick={props.onToggleHistory}
              className="flex items-center gap-2 rounded-[var(--radius)] border border-[var(--border)] px-4 py-2.5 text-sm font-bold"
            >
              <History size={15} aria-hidden />
              Histórico
            </button>
          </div>
        </div>
      )}

      {props.historyOpen ? (
        <div className="mt-3 rounded-lg bg-[var(--surface)] p-3 text-sm">
          <p className="text-xs font-bold tracking-wide text-[var(--dim)] uppercase">
            Histórico deste anúncio com {question.buyer_username}
          </p>
          {historyQuery.isPending ? (
            <p className="mt-2 text-[var(--dim)]">Carregando…</p>
          ) : history.length === 0 ? (
            <p className="mt-2 text-[var(--dim)]">
              Nenhuma outra pergunta deste comprador neste anúncio.
            </p>
          ) : (
            <ul className="mt-2 flex flex-col gap-2">
              {history.map((item) => (
                <li key={item.id}>
                  <p>{item.question_text}</p>
                  {item.answer_text ? (
                    <p className="text-[var(--dim)]">
                      Resposta ({item.answered_by}): {item.answer_text}
                    </p>
                  ) : (
                    <p className="text-[var(--dim)]">Sem resposta ainda.</p>
                  )}
                </li>
              ))}
            </ul>
          )}
        </div>
      ) : null}
    </article>
  );
}
