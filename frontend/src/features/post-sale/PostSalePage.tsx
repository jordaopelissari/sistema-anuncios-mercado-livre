import { useEffect, useMemo, useRef, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  AlertTriangle,
  ArrowLeft,
  Check,
  Clock,
  Loader2,
  LogOut,
  MessageCircle,
  RefreshCw,
  RotateCcw,
  Search,
  Send,
  Truck,
} from "lucide-react";
import { api } from "../../api/client";
import type {
  PostSaleConversation,
  PostSaleMessage,
} from "../../api/types";
import { SkeletonRows, WaitPopup } from "../../components/shared";

const MAX_TEXT = 350;
const PAGE_SIZE = 30;

function shipmentLabel(conversation: PostSaleConversation): string {
  const status = conversation.shipment_status;
  const labels: Record<string, string> = {
    pending: "Envio pendente",
    handling: "Em preparação",
    ready_to_ship: "Pronto para despachar",
    shipped: "Enviado",
    delivered: "Entregue",
    not_delivered: "Não entregue",
    cancelled: "Envio cancelado",
  };
  return labels[status] ?? (status || "Envio sem status");
}

function syncLabel(message: PostSaleMessage): string {
  switch (message.sync_status) {
    case "queued":
      return "Na fila de envio";
    case "sending":
      return "Enviando…";
    case "sent":
      return "Enviada";
    case "failed":
      return "Falhou o envio";
    default:
      return "";
  }
}

function directionLabel(message: PostSaleMessage): string {
  if (message.direction === "seller")
    return message.sent_by ? `Você (${message.sent_by})` : "Você";
  if (message.direction === "buyer") return "Comprador";
  return "Mercado Livre";
}

function dayLabel(value: string): string {
  return new Date(value).toLocaleDateString("pt-BR", {
    day: "2-digit",
    month: "long",
    year: "numeric",
  });
}

export function PostSalePage(props: {
  storeId: string;
  canAnswer: boolean;
  onBack: () => void;
  onLogout: () => void;
  onOpenDispatch: () => void;
}) {
  const queryClient = useQueryClient();
  const [filter, setFilter] = useState<"all" | "unread">("all");
  const [search, setSearch] = useState("");
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [drafts, setDrafts] = useState<Record<string, string>>({});
  const [notice, setNotice] = useState("");
  const refreshedFor = useRef<string | null>(null);

  const listQuery = useQuery({
    queryKey: ["post-sale-conversations", props.storeId, filter, search],
    queryFn: () =>
      api.listPostSaleConversations({
        storeId: props.storeId,
        search,
        filter,
        offset: 0,
        limit: PAGE_SIZE,
      }),
    refetchInterval: 20000,
  });

  const detailQuery = useQuery({
    queryKey: ["post-sale-conversation", props.storeId, selectedId],
    queryFn: () =>
      api.getPostSaleConversation({
        id: selectedId ?? "",
        storeId: props.storeId,
      }),
    enabled: !!selectedId,
    refetchInterval: (query) =>
      query.state.data?.messages.some(
        (message) =>
          message.sync_status === "queued" ||
          message.sync_status === "sending",
      )
        ? 3000
        : 20000,
  });

  const refreshMutation = useMutation({
    mutationFn: (id: string) =>
      api.refreshPostSaleConversation({ id, storeId: props.storeId }),
    onSuccess: (data) => {
      queryClient.setQueryData(
        ["post-sale-conversation", props.storeId, data.conversation.id],
        data,
      );
      queryClient.invalidateQueries({
        queryKey: ["post-sale-conversations"],
      });
      queryClient.invalidateQueries({ queryKey: ["post-sale-unread"] });
      if (data.refresh_error)
        setNotice(
          `Não deu para atualizar no Mercado Livre agora: ${data.refresh_error}`,
        );
    },
    onError: () =>
      setNotice("Não deu para atualizar a conversa agora. Tente de novo."),
  });

  useEffect(() => {
    if (!selectedId) {
      refreshedFor.current = null;
      return;
    }
    if (refreshedFor.current === selectedId) return;
    refreshedFor.current = selectedId;
    refreshMutation.mutate(selectedId);
  }, [selectedId]);

  const sendMutation = useMutation({
    mutationFn: (args: { id: string; text: string }) =>
      api.sendPostSaleMessage({
        id: args.id,
        companyId: props.storeId,
        text: args.text,
      }),
    onSuccess: (_data, args) => {
      setDrafts((prev) => ({ ...prev, [args.id]: "" }));
      setNotice(
        "Mensagem registrada na fila de envio ao Mercado Livre. " +
          "Ela só consta como enviada após a confirmação de lá.",
      );
      queryClient.invalidateQueries({
        queryKey: ["post-sale-conversation", props.storeId, args.id],
      });
      queryClient.invalidateQueries({
        queryKey: ["post-sale-conversations"],
      });
    },
    onError: (error) =>
      setNotice(
        error instanceof Error
          ? error.message
          : "Não foi possível registrar a mensagem. Tente de novo.",
      ),
  });

  const retryMutation = useMutation({
    mutationFn: (message: PostSaleMessage) =>
      api.retryPostSaleMessage({
        id: message.id,
        storeId: props.storeId,
      }),
    onSuccess: () => {
      setNotice("Mensagem de volta à fila de envio ao Mercado Livre.");
      queryClient.invalidateQueries({
        queryKey: ["post-sale-conversation"],
      });
    },
    onError: () =>
      setNotice("Não foi possível reenviar agora. Tente de novo."),
  });

  const conversations = listQuery.data?.conversations ?? [];
  const unreadTotal = listQuery.data?.unread_total ?? 0;
  const detail = detailQuery.data;
  const conversation = detail?.conversation ?? null;
  const draft = selectedId ? (drafts[selectedId] ?? "") : "";
  const draftTooLong = draft.trim().length > MAX_TEXT;

  const groupedMessages = useMemo(() => {
    const groups: Array<{
      day: string;
      messages: PostSaleMessage[];
    }> = [];
    for (const message of detail?.messages ?? []) {
      const day = dayLabel(message.ml_created_at ?? message.created_at);
      const last = groups[groups.length - 1];
      if (last && last.day === day) last.messages.push(message);
      else groups.push({ day, messages: [message] });
    }
    return groups;
  }, [detail?.messages]);

  function openConversation(id: string) {
    setSelectedId(id);
    setNotice("");
  }

  return (
    <>
      <div className="bg-[var(--header-bg)] text-[var(--header-text)]">
        <div className="mx-auto w-full max-w-6xl px-4 pt-safe pb-5">
          <div className="mt-4 flex items-center gap-3">
            <button
              type="button"
              onClick={props.onBack}
              aria-label="Voltar à página inicial do painel"
              className="group flex min-h-11 shrink-0 items-center gap-1.5 rounded-full border border-[var(--header-border)] px-3 py-2 text-sm font-bold"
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
                Pós-venda
              </h1>
              <p className="truncate text-xs opacity-70">
                {unreadTotal > 0
                  ? `${unreadTotal} mensagem(ns) não lida(s) de compradores.`
                  : "Conversas com compradores depois da compra."}
              </p>
            </div>
            <button
              type="button"
              onClick={props.onLogout}
              aria-label="Sair da área do admin"
              className="flex min-h-11 shrink-0 items-center gap-1.5 rounded-full border border-[var(--header-border)] px-3 py-2 text-sm font-bold"
            >
              <LogOut size={16} aria-hidden />
              Sair
            </button>
          </div>
        </div>
      </div>

      <main className="mx-auto w-full max-w-6xl px-4 pt-5 pb-10">
        {!props.canAnswer ? (
          <p className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-4 py-3 text-sm">
            Sem liberação para responder no pós-venda. A liberação é a
            mesma de responder perguntas; peça ao administrador da loja.
          </p>
        ) : (
          <div className="flex flex-col gap-4">
            {listQuery.data?.local_integration ? (
              <p
                role="status"
                className="rounded-[var(--radius)] border border-[var(--warning-border)] bg-[var(--warning-soft)] px-4 py-3 text-sm"
              >
                Integração local/mock ativa: as conversas reais só
                aparecem com a loja conectada ao Mercado Livre real.
              </p>
            ) : null}

            <div aria-live="polite">
              {notice ? (
                <p
                  role="status"
                  className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-4 py-3 text-sm break-words"
                >
                  {notice}
                </p>
              ) : null}
            </div>

            <div className="grid gap-4 lg:grid-cols-[360px_minmax(0,1fr)]">
              <section
                aria-label="Conversas pós-venda"
                className={`${
                  selectedId ? "hidden lg:block" : "block"
                } rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-3`}
              >
                <div className="flex flex-col gap-2">
                  <label className="flex min-h-11 items-center gap-2 rounded-lg border border-[var(--border)] px-3">
                    <Search size={16} aria-hidden className="shrink-0" />
                    <span className="sr-only">
                      Buscar por comprador, pedido ou produto
                    </span>
                    <input
                      value={search}
                      onChange={(event) => setSearch(event.target.value)}
                      placeholder="Comprador, pedido ou produto"
                      className="min-w-0 flex-1 bg-transparent text-base outline-none"
                    />
                  </label>
                  <div
                    className="grid grid-cols-2 gap-2"
                    role="tablist"
                    aria-label="Filtro de conversas"
                  >
                    {(
                      [
                        { key: "all", label: "Todas" },
                        {
                          key: "unread",
                          label:
                            unreadTotal > 0
                              ? `Não lidas (${unreadTotal})`
                              : "Não lidas",
                        },
                      ] as const
                    ).map((tab) => (
                      <button
                        key={tab.key}
                        type="button"
                        role="tab"
                        aria-selected={filter === tab.key}
                        onClick={() => setFilter(tab.key)}
                        className={
                          filter === tab.key
                            ? "min-h-11 rounded-[var(--radius)] bg-[var(--accent)] px-2 py-2 text-sm font-bold text-[var(--accent-ink)]"
                            : "min-h-11 rounded-[var(--radius)] border border-[var(--border)] px-2 py-2 text-sm font-bold"
                        }
                      >
                        {tab.label}
                      </button>
                    ))}
                  </div>
                </div>

                {listQuery.isPending ? (
                  <>
                    <SkeletonRows count={5} framed={false} />
                    <WaitPopup />
                  </>
                ) : conversations.length === 0 ? (
                  <p className="mt-4 flex items-start gap-2 text-sm text-[var(--dim)]">
                    <MessageCircle
                      size={17}
                      aria-hidden
                      className="mt-0.5 shrink-0"
                    />
                    Nenhuma conversa pós-venda aqui ainda. As conversas
                    aparecem após a sincronização dos pedidos pagos e
                    das mensagens não lidas do Mercado Livre.
                  </p>
                ) : (
                  <ul className="mt-3 flex flex-col gap-2">
                    {conversations.map((item) => (
                      <li key={item.id}>
                        <button
                          type="button"
                          onClick={() => openConversation(item.id)}
                          aria-current={
                            selectedId === item.id ? "true" : undefined
                          }
                          className={`w-full rounded-lg border p-3 text-left ${
                            selectedId === item.id
                              ? "border-[var(--accent)]"
                              : "border-[var(--border)]"
                          }`}
                        >
                          <span className="flex items-start justify-between gap-2">
                            <span className="min-w-0 truncate text-sm font-bold">
                              {item.buyer_nickname || "Comprador"}
                            </span>
                            {item.unread_count > 0 ? (
                              <span className="shrink-0 rounded-full bg-[var(--warning-soft)] px-2 py-0.5 text-xs font-extrabold text-[var(--warning)]">
                                {item.unread_count} não lida(s)
                              </span>
                            ) : null}
                          </span>
                          <span className="mt-0.5 block truncate text-xs text-[var(--dim)]">
                            {item.product_title || "Produto da venda"}
                          </span>
                          <span className="mt-0.5 block text-xs text-[var(--dim)]">
                            Pedido {item.order_id || item.pack_id} ·{" "}
                            {shipmentLabel(item)}
                          </span>
                          {item.last_message_text ? (
                            <span className="mt-1 line-clamp-2 block text-sm break-words">
                              {item.last_message_direction === "seller"
                                ? "Você: "
                                : ""}
                              {item.last_message_text}
                            </span>
                          ) : null}
                          {item.last_message_at ? (
                            <span className="mt-1 block text-xs text-[var(--dim)]">
                              {new Date(
                                item.last_message_at,
                              ).toLocaleString("pt-BR")}
                            </span>
                          ) : null}
                        </button>
                      </li>
                    ))}
                  </ul>
                )}
                {listQuery.error ? (
                  <p role="alert" className="mt-2 text-sm text-[var(--danger)]">
                    A consulta de conversas falhou. Tente de novo.
                  </p>
                ) : null}
              </section>

              <section
                aria-label="Conversa selecionada"
                className={`${
                  selectedId ? "block" : "hidden lg:block"
                } min-w-0 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)]`}
              >
                {!conversation ? (
                  <p className="p-4 text-sm text-[var(--dim)]">
                    Escolha uma conversa para ver as mensagens e
                    responder. Nada é enviado sem você revisar e clicar
                    em enviar.
                  </p>
                ) : (
                  <div className="flex min-h-full flex-col">
                    <div className="border-b border-[var(--border)] p-3">
                      <div className="flex items-start gap-2">
                        <button
                          type="button"
                          onClick={() => setSelectedId(null)}
                          className="flex min-h-11 shrink-0 items-center gap-1 rounded-full border border-[var(--border)] px-3 text-sm font-bold lg:hidden"
                        >
                          <ArrowLeft size={15} aria-hidden />
                          Conversas
                        </button>
                        <div className="min-w-0 flex-1">
                          <h2 className="truncate text-base font-extrabold">
                            {conversation.buyer_nickname || "Comprador"}
                          </h2>
                          <p className="text-xs break-words text-[var(--dim)]">
                            {conversation.product_title ||
                              "Produto da venda"}{" "}
                            · Pedido{" "}
                            {conversation.order_id || conversation.pack_id}
                            {conversation.pack_id !==
                            conversation.order_id
                              ? ` · Pack ${conversation.pack_id}`
                              : ""}{" "}
                            · {shipmentLabel(conversation)}
                            {conversation.handling_deadline
                              ? ` · Prazo de postagem ${new Date(
                                  conversation.handling_deadline,
                                ).toLocaleString("pt-BR")}`
                              : ""}
                          </p>
                        </div>
                        <button
                          type="button"
                          disabled={refreshMutation.isPending}
                          onClick={() =>
                            refreshMutation.mutate(conversation.id)
                          }
                          className="flex min-h-11 shrink-0 items-center gap-1.5 rounded-full border border-[var(--border)] px-3 text-sm font-bold disabled:opacity-60"
                        >
                          {refreshMutation.isPending ? (
                            <Loader2
                              size={15}
                              aria-hidden
                              className="animate-spin"
                            />
                          ) : (
                            <RefreshCw size={15} aria-hidden />
                          )}
                          Atualizar
                        </button>
                      </div>
                      <button
                        type="button"
                        onClick={props.onOpenDispatch}
                        className="mt-2 flex min-h-11 items-center gap-2 rounded-[var(--radius)] border border-[var(--border)] px-3 text-sm font-bold"
                      >
                        <Truck size={15} aria-hidden />
                        Ver em Despachar hoje
                      </button>
                      {detail?.refresh_error ? (
                        <p
                          role="alert"
                          className="mt-2 text-xs break-words text-[var(--danger)]"
                        >
                          Atualização no Mercado Livre falhou:{" "}
                          {detail.refresh_error}
                        </p>
                      ) : null}
                    </div>

                    <div
                      className="flex flex-col gap-3 p-3"
                      aria-label="Mensagens da conversa"
                    >
                      {detailQuery.isPending ? (
                        <SkeletonRows count={4} framed={false} />
                      ) : groupedMessages.length === 0 ? (
                        <p className="text-sm text-[var(--dim)]">
                          Nenhuma mensagem nesta conversa ainda. Quem
                          costuma começar é o comprador; se precisar
                          falar primeiro, revise o texto e envie.
                        </p>
                      ) : (
                        groupedMessages.map((group) => (
                          <div key={group.day} className="flex flex-col gap-2">
                            <p className="text-center text-xs font-bold text-[var(--dim)]">
                              {group.day}
                            </p>
                            {group.messages.map((message) => (
                              <article
                                key={message.id}
                                className={`max-w-[92%] rounded-lg border p-3 sm:max-w-[80%] ${
                                  message.direction === "seller"
                                    ? "self-end border-[var(--accent)]/60"
                                    : "self-start border-[var(--border)]"
                                }`}
                              >
                                <p className="text-xs font-bold text-[var(--dim)]">
                                  {directionLabel(message)} ·{" "}
                                  {new Date(
                                    message.ml_created_at ??
                                      message.created_at,
                                  ).toLocaleString("pt-BR")}
                                </p>
                                <p className="mt-1 text-sm break-words whitespace-pre-wrap">
                                  {message.message_text}
                                </p>
                                {message.direction === "seller" &&
                                message.sync_status ? (
                                  <p
                                    className={`mt-1 flex items-center gap-1 text-xs font-bold ${
                                      message.sync_status === "failed"
                                        ? "text-[var(--danger)]"
                                        : "text-[var(--dim)]"
                                    }`}
                                  >
                                    {message.sync_status === "sent" ? (
                                      <Check size={13} aria-hidden />
                                    ) : message.sync_status ===
                                      "failed" ? (
                                      <AlertTriangle
                                        size={13}
                                        aria-hidden
                                      />
                                    ) : (
                                      <Clock size={13} aria-hidden />
                                    )}
                                    {syncLabel(message)}
                                  </p>
                                ) : null}
                                {message.sync_message ? (
                                  <p className="mt-1 text-xs break-words text-[var(--dim)]">
                                    {message.sync_message}
                                  </p>
                                ) : null}
                                {message.sync_status === "failed" ? (
                                  <button
                                    type="button"
                                    disabled={retryMutation.isPending}
                                    onClick={() =>
                                      retryMutation.mutate(message)
                                    }
                                    className="mt-2 flex min-h-11 items-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-3 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
                                  >
                                    <RotateCcw size={15} aria-hidden />
                                    Reenviar
                                  </button>
                                ) : null}
                              </article>
                            ))}
                          </div>
                        ))
                      )}
                    </div>

                    <div className="sticky bottom-0 mt-auto border-t border-[var(--border)] bg-[var(--surface)] p-3 pb-[max(0.75rem,env(safe-area-inset-bottom))]">
                      <label
                        htmlFor="post-sale-draft"
                        className="text-xs font-bold text-[var(--dim)]"
                      >
                        Resposta ao comprador (revise antes de enviar)
                      </label>
                      <textarea
                        id="post-sale-draft"
                        value={draft}
                        onChange={(event) =>
                          setDrafts((prev) => ({
                            ...prev,
                            [conversation.id]: event.target.value,
                          }))
                        }
                        rows={3}
                        placeholder="Escreva a mensagem pós-venda…"
                        aria-describedby="post-sale-draft-hint"
                        className="mt-1 w-full rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-base"
                      />
                      <div className="mt-1 flex flex-wrap items-center gap-2">
                        <p
                          id="post-sale-draft-hint"
                          className={`min-w-0 flex-1 text-xs break-words ${
                            draftTooLong
                              ? "font-bold text-[var(--danger)]"
                              : "text-[var(--dim)]"
                          }`}
                        >
                          {draft.trim().length}/{MAX_TEXT} caracteres.
                          Sem link, e-mail, telefone ou rede social: o
                          Mercado Livre modera e pode bloquear.
                        </p>
                        <button
                          type="button"
                          disabled={
                            sendMutation.isPending ||
                            draft.trim().length === 0 ||
                            draftTooLong
                          }
                          onClick={() =>
                            sendMutation.mutate({
                              id: conversation.id,
                              text: draft.trim(),
                            })
                          }
                          className="flex min-h-11 min-w-11 items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
                        >
                          {sendMutation.isPending ? (
                            <Loader2
                              size={15}
                              aria-hidden
                              className="animate-spin"
                            />
                          ) : (
                            <Send size={15} aria-hidden />
                          )}
                          Enviar
                        </button>
                      </div>
                    </div>
                  </div>
                )}
              </section>
            </div>
          </div>
        )}
      </main>
    </>
  );
}
