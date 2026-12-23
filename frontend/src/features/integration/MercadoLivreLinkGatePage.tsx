import { useEffect, useRef } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { Link2, Loader2, LogOut, RefreshCw } from "lucide-react";
import { api } from "../../api/client";
import type { MlConnectionStatus } from "../../api/types";
import { FarolAnimated } from "../../components/FarolAnimated";
import { MercadoLivreConnectionCard } from "./MercadoLivreConnectionCard";

export function MercadoLivreLinkGatePage(props: {
  storeId: string;
  storeName: string;
  username: string;
  status: MlConnectionStatus;
  onLogout: () => void;
}) {
  const queryClient = useQueryClient();
  const syncStartedRef = useRef(false);
  const syncRequired = props.status.sync_required;
  const canManage = props.status.can_manage_connection;
  const jobActive = ["queued", "running"].includes(
    props.status.latest_import?.status ?? "",
  ) || ["queued", "running"].includes(
    props.status.latest_sync?.status ?? "",
  );

  const importMutation = useMutation({
    mutationFn: () => api.importMlAds({ storeId: props.storeId }),
    onSuccess: () =>
      queryClient.invalidateQueries({
        queryKey: ["ml-connection", props.storeId],
      }),
  });

  useEffect(() => {
    if (!syncRequired || !canManage || jobActive) return;
    if (syncStartedRef.current) return;
    syncStartedRef.current = true;
    importMutation.mutate();
  }, [syncRequired, canManage, jobActive]);

  return (
    <div className="min-h-screen bg-[var(--bg)] text-[var(--text)]">
      <div className="bg-[var(--header-bg)] text-[var(--header-text)]">
        <div className="mx-auto w-full max-w-5xl px-4 pt-safe pb-5">
          <div className="mt-4 flex items-center gap-3">
            <div className="min-w-0 flex-1">
              <h1 className="truncate text-lg leading-tight font-extrabold">
                {props.storeName}
              </h1>
              <p className="truncate text-xs opacity-70">
                Logado como {props.username}
              </p>
            </div>
            <button
              type="button"
              onClick={props.onLogout}
              aria-label="Sair da área logada"
              className="flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--header-border)] px-3 py-2 text-sm font-bold"
            >
              <LogOut size={16} aria-hidden />
              Sair
            </button>
          </div>
        </div>
      </div>
      <main className="mx-auto w-full max-w-xl px-4 pt-10 pb-10">
        <div className="flex flex-col items-center text-center">
          <FarolAnimated size={72} className="block h-[72px] w-[72px] shrink-0 rounded-[var(--radius)] shadow-[0_12px_32px_rgb(255_204_0/0.28)] ring-1 ring-black/10" />
          <h2 className="mt-6 flex items-center gap-2 text-2xl font-extrabold tracking-tight">
            {syncRequired ? (
              <RefreshCw size={24} aria-hidden />
            ) : (
              <Link2 size={24} aria-hidden />
            )}
            {syncRequired
              ? "Sincronizando com o Mercado Livre"
              : "Conecte sua conta do Mercado Livre"}
          </h2>
          <p className="mt-3 leading-relaxed text-[var(--dim)]">
            {syncRequired
              ? "A loja já está vinculada. A sincronização inicial dos anúncios é obrigatória e continua mesmo se você fechar esta página: ao voltar, você retorna para esta tela até ela terminar."
              : "O FarolML só libera a loja depois de vincular a conta vendedora do Mercado Livre e concluir a sincronização inicial dos anúncios."}
          </p>
          {syncRequired && jobActive ? (
            <p className="mt-4 flex items-center gap-2 text-sm font-semibold">
              <Loader2 size={16} aria-hidden className="animate-spin" />
              Sincronização em andamento…
            </p>
          ) : null}
          {importMutation.isError ? (
            <p role="alert" className="mt-4 rounded-lg bg-[var(--danger-soft)] px-3 py-2.5 text-sm font-semibold text-[var(--danger)]">
              Não foi possível iniciar a sincronização agora. Use o botão
              de importar abaixo para tentar de novo.
            </p>
          ) : null}
          {!canManage ? (
            <p className="mt-4 rounded-lg bg-[var(--warning-soft)] px-3 py-2.5 text-sm leading-relaxed text-[var(--warning)]">
              Só o super usuário da loja, com a liberação de conectar o
              Mercado Livre, pode fazer o vínculo. Peça para ele entrar e
              conectar a conta; depois disso a loja libera para todos.
            </p>
          ) : null}
        </div>
        <section
          aria-label="Vínculo com o Mercado Livre"
          className="mt-8 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-4 py-4"
        >
          <MercadoLivreConnectionCard
            storeId={props.storeId}
            canManage={canManage}
          />
        </section>
      </main>
    </div>
  );
}
