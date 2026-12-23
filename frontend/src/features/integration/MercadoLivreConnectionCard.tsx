import { useEffect, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  Check,
  Download,
  Link2,
  Loader2,
  RefreshCw,
  TriangleAlert,
  Unlink,
} from "lucide-react";
import { api } from "../../api/client";
import { ConfirmDialog } from "../../components/ConfirmDialog";
import { ScreenTutorial } from "../tutorial/ScreenTutorial";

function formatDate(value: string | null): string {
  if (!value) return "—";
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return "—";
  return date.toLocaleString("pt-BR", {
    day: "2-digit",
    month: "2-digit",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit",
  });
}

export function MercadoLivreConnectionCard(props: {
  storeId: string;
  canManage: boolean;
}) {
  const queryClient = useQueryClient();
  const [returnMessage, setReturnMessage] = useState<string | null>(null);
  const [returnError, setReturnError] = useState<string | null>(null);
  const [disconnectConfirmOpen, setDisconnectConfirmOpen] = useState(false);

  useEffect(() => {
    const params = new URLSearchParams(window.location.search);
    const ml = params.get("ml");
    if (!ml) return;
    if (ml === "conectado") {
      setReturnMessage(
        "Loja conectada ao Mercado Livre. A importação dos anúncios existentes começou.",
      );
    } else if (ml === "erro") {
      setReturnError(
        params.get("motivo") ??
          "Não foi possível conectar ao Mercado Livre. Tente de novo.",
      );
    }
    params.delete("ml");
    params.delete("motivo");
    const query = params.toString();
    window.history.replaceState(
      null,
      "",
      window.location.pathname + (query ? `?${query}` : ""),
    );
  }, []);

  const statusQuery = useQuery({
    queryKey: ["ml-connection", props.storeId],
    queryFn: () => api.getMlConnection({ storeId: props.storeId }),

    refetchInterval: (query) =>
      ["queued", "running"].includes(
        query.state.data?.latest_import?.status ?? "",
      ) ||
      ["queued", "running"].includes(
        query.state.data?.latest_sync?.status ?? "",
      )
        ? 3000
        : false,
  });
  const status = statusQuery.data ?? null;

  const invalidate = () =>
    queryClient.invalidateQueries({
      queryKey: ["ml-connection", props.storeId],
    });

  const connectMutation = useMutation({
    mutationFn: () => api.startMlConnection({ storeId: props.storeId }),
    onSuccess: (data) => {
      window.location.href = data.authorization_url;
    },
  });
  const disconnectMutation = useMutation({
    mutationFn: () => api.disconnectMl({ storeId: props.storeId }),
    onSuccess: invalidate,
  });
  const importMutation = useMutation({
    mutationFn: () => api.importMlAds({ storeId: props.storeId }),
    onSuccess: invalidate,
  });
  const syncMutation = useMutation({
    mutationFn: () => api.syncMlAds({ storeId: props.storeId }),
    onSuccess: invalidate,
  });

  const actionError =
    connectMutation.error ??
    disconnectMutation.error ??
    importMutation.error ??
    syncMutation.error;
  const importing = ["queued", "running"].includes(
    status?.latest_import?.status ?? "",
  );
  const syncing = ["queued", "running"].includes(
    status?.latest_sync?.status ?? "",
  );

  useEffect(() => {
    if (status?.latest_sync?.status !== "done") return;
    queryClient.invalidateQueries({ queryKey: ["ads"] });
    queryClient.invalidateQueries({ queryKey: ["ads-all"] });
    queryClient.invalidateQueries({ queryKey: ["questions"] });
    queryClient.invalidateQueries({ queryKey: ["price-queues"] });
  }, [queryClient, status?.latest_sync?.id, status?.latest_sync?.status]);

  return (
    <div className="flex flex-col gap-3">
      <p className="text-sm leading-relaxed text-[var(--dim)]">
        Conecte a conta do Mercado Livre desta loja para importar os
        anúncios existentes e sincronizar preços, perguntas e a disputa
        de catálogo. A autorização é feita na página do próprio Mercado
        Livre; a senha da conta nunca passa pelo FarolML.
      </p>

      {returnMessage ? (
        <p className="flex items-start gap-2 rounded-lg bg-[var(--success-soft)] px-3 py-2.5 text-sm font-semibold text-[var(--success)]">
          <Check size={16} aria-hidden className="mt-0.5 shrink-0" />
          {returnMessage}
        </p>
      ) : null}
      {returnError ? (
        <p
          role="alert"
          className="flex items-start gap-2 rounded-lg bg-[var(--danger-soft)] px-3 py-2.5 text-sm font-semibold text-[var(--danger)]"
        >
          <TriangleAlert size={16} aria-hidden className="mt-0.5 shrink-0" />
          {returnError}
        </p>
      ) : null}

      {statusQuery.isLoading ? (
        <p className="flex items-center gap-2 text-sm text-[var(--dim)]">
          <Loader2 size={16} aria-hidden className="animate-spin" />
          Verificando a conexão…
        </p>
      ) : status?.local_integration ? (
        <p className="rounded-lg bg-[var(--warning-soft)] px-3 py-2.5 text-sm leading-relaxed text-[var(--warning)]">
          Neste ambiente os dados são de exemplo e nenhuma loja real
          pode ser conectada aqui.
        </p>
      ) : status?.connected ? (
        <div className="flex flex-col gap-1.5 text-sm">
          <p className="flex items-center gap-2 font-bold text-[var(--success)]">
            <Check size={16} aria-hidden />
            Conectado como {status.nickname || "loja do Mercado Livre"}
          </p>
          <p className="text-[var(--dim)]">
            Conectado por {status.connected_by || "—"} em{" "}
            {formatDate(status.connected_at)} · Última sincronização:{" "}
            {formatDate(status.last_sync_at)}
          </p>
          {status.last_error ? (
            <p className="text-[var(--warning)]">
              Último aviso da sincronização: {status.last_error}
            </p>
          ) : null}
        </div>
      ) : status?.status === "needs_reconnect" ? (
        <p
          role="alert"
          className="flex items-start gap-2 rounded-lg bg-[var(--danger-soft)] px-3 py-2.5 text-sm font-semibold text-[var(--danger)]"
        >
          <TriangleAlert size={16} aria-hidden className="mt-0.5 shrink-0" />
          A autorização expirou ou foi revogada no Mercado Livre.
          Reconecte a loja para voltar a sincronizar.
        </p>
      ) : (
        <p className="text-sm font-semibold">
          Esta loja ainda não está conectada ao Mercado Livre.
        </p>
      )}

      {status?.latest_import ? (
        <p className="text-sm text-[var(--dim)]">
          {importing ? (
            <span className="flex items-center gap-2">
              <Loader2 size={15} aria-hidden className="animate-spin" />
              Importando anúncios: {status.latest_import.imported_items}
              {status.latest_import.total_items > 0
                ? ` de ${status.latest_import.total_items}`
                : ""}
              …
            </span>
          ) : (
            <>
              Última importação:{" "}
              {status.latest_import.message ||
                `${status.latest_import.imported_items} anúncio(s)`}{" "}
              ({formatDate(status.latest_import.finished_at)})
            </>
          )}
        </p>
      ) : null}

      {status?.latest_sync ? (
        <p className="text-sm text-[var(--dim)]">
          {syncing ? (
            <span className="flex items-center gap-2">
              <Loader2 size={15} aria-hidden className="animate-spin" />
              Sincronizando anúncios com o Mercado Livre…
            </span>
          ) : status.latest_sync.status === "error" ? (
            <span role="alert" className="font-semibold text-[var(--danger)]">
              Sincronização falhou:{" "}
              {status.latest_sync.message || "tente de novo em alguns minutos."}
            </span>
          ) : (
            <>
              Última sincronização:{" "}
              {status.latest_sync.message ||
                `${status.latest_sync.imported_items} anúncio(s)`}{" "}
              ({formatDate(status.latest_sync.finished_at)})
            </>
          )}
        </p>
      ) : null}

      {props.canManage && !status?.local_integration ? (
        <div className="flex flex-wrap gap-2">
          {!status?.connected ? (
            <button
              type="button"
              onClick={() => connectMutation.mutate()}
              disabled={connectMutation.isPending}
              className="flex items-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
            >
              {connectMutation.isPending ? (
                <Loader2 size={16} aria-hidden className="animate-spin" />
              ) : (
                <Link2 size={16} aria-hidden />
              )}
              {status?.status === "needs_reconnect"
                ? "Reconectar Mercado Livre"
                : "Conectar Mercado Livre"}
            </button>
          ) : (
            <>
              <button
                type="button"
                onClick={() => importMutation.mutate()}
                disabled={importMutation.isPending || importing || syncing}
                className="flex items-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
              >
                {importMutation.isPending || importing ? (
                  <Loader2 size={16} aria-hidden className="animate-spin" />
                ) : (
                  <Download size={16} aria-hidden />
                )}
                Importar anúncios agora
              </button>
              <button
                type="button"
                onClick={() => syncMutation.mutate()}
                disabled={syncMutation.isPending || syncing || importing}
                className="flex items-center gap-2 rounded-[var(--radius)] border border-[var(--border)] px-4 py-2.5 text-sm font-bold disabled:opacity-60"
              >
                {syncMutation.isPending || syncing ? (
                  <Loader2 size={16} aria-hidden className="animate-spin" />
                ) : (
                  <RefreshCw size={16} aria-hidden />
                )}
                Sincronizar anúncios
              </button>
              <button
                type="button"
                aria-haspopup="dialog"
                onClick={(event) => {
                  event.currentTarget.focus();
                  disconnectMutation.reset();
                  setDisconnectConfirmOpen(true);
                }}
                disabled={disconnectMutation.isPending}
                className="flex items-center gap-2 rounded-[var(--radius)] border border-[var(--border)] px-4 py-2.5 text-sm font-bold disabled:opacity-60"
              >
                <Unlink size={16} aria-hidden />
                Desconectar
              </button>
            </>
          )}
        </div>
      ) : null}

      {!props.canManage && !status?.local_integration ? (
        <p className="text-xs leading-relaxed text-[var(--dim)]">
          Conectar, desconectar, importar e sincronizar é função do super usuário da
          loja com a liberação “Conectar o Mercado Livre”.
        </p>
      ) : null}

      <ScreenTutorial storeId={props.storeId} tutorial="ml-connection" />
      {actionError ? (
        <p role="alert" className="text-sm font-semibold text-[var(--danger)]">
          {actionError instanceof Error
            ? actionError.message
            : "Não foi possível concluir agora. Tente de novo."}
        </p>
      ) : null}

      {disconnectConfirmOpen ? (
        <ConfirmDialog
          title="Desconectar o Mercado Livre?"
          description={
            <>
              Loja conectada:{" "}
              <strong className="text-[var(--text)]">
                {status?.nickname || "loja do Mercado Livre"}
              </strong>
              . A sincronização para, o token é apagado e a loja volta
              para a tela de vínculo até reconectar. Os anúncios já
              importados continuam no painel.
            </>
          }
          confirmLabel="Desconectar e apagar token"
          pending={disconnectMutation.isPending}
          pendingLabel="Desconectando e apagando token…"
          destructive
          error={
            disconnectMutation.error
              ? `${
                  disconnectMutation.error instanceof Error
                    ? disconnectMutation.error.message
                    : "Não foi possível desconectar agora."
                } Tente de novo pelo botão de desconectar ou cancele.`
              : null
          }
          onCancel={() => setDisconnectConfirmOpen(false)}
          onConfirm={() =>
            disconnectMutation.mutate(undefined, {
              onSuccess: () => setDisconnectConfirmOpen(false),
            })
          }
        />
      ) : null}
    </div>
  );
}
