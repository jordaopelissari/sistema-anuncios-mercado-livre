import { useEffect, useState, type FormEvent } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { AlertTriangle, ArrowLeft, ListChecks, Lock, Mail, ShieldCheck, SlidersHorizontal } from "lucide-react";
import { api } from "../../api/client";
import { LimitsSettings } from "../settings/LimitsSettings";
import { RateLimitSettings } from "../integration/RateLimitSettings";
import { PERMISSION_DEFS } from "../settings/permission-defs";
import { PLANS, planName } from "../plans/plans";
import { FIELDS, LOGO_CLASS, LOGO_SIZE_PX, storeLogoSrc, type PermissionPatch, type Store, type UserPermissions } from "../../lib/app-helpers";

export function AdminStoreDetail(props: {
  store: Store;
  currentUsername: string;
  onBack: () => void;
}) {
  const store = props.store;
  const queryClient = useQueryClient();
  const permsQuery = useQuery({
    queryKey: ["user-permissions", store.id],
    queryFn: () => api.getUserPermissions({ storeId: store.id }),
  });

  const mlConnectionQuery = useQuery({
    queryKey: ["ml-connection", store.id],
    queryFn: () => api.getMlConnection({ storeId: store.id }),
  });
  const mlLinked =
    mlConnectionQuery.data?.connected === true ||
    mlConnectionQuery.data?.status === "needs_reconnect";
  const mlNickname = mlConnectionQuery.data?.nickname ?? "";

  const settingsQuery = useQuery({
    queryKey: ["settings", store.id],
    queryFn: () => api.getSettings({ storeId: store.id }),
  });
  const photoLimit = settingsQuery.data?.settings.photo_limit_per_ad ?? 50;
  const photoLimitMax =
    settingsQuery.data?.settings.photo_limit_max ?? 50;
  const aiThreshold =
    settingsQuery.data?.settings.ai_confidence_threshold ?? 0.65;

  const registered = store.manager_email != null;

  const [notice, setNotice] = useState<string | null>(null);
  const [accessLink, setAccessLink] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const [managerName, setManagerName] = useState(store.manager_username);
  const [managerEmail, setManagerEmail] = useState(store.manager_email ?? "");

  const [emailDraft, setEmailDraft] = useState(store.manager_email ?? "");

  const [managerPerms, setManagerPerms] = useState<UserPermissions | null>(
    null,
  );
  useEffect(() => {
    const row =
      (permsQuery.data?.users ?? []).find(
        (u) => u.username === store.manager_username,
      ) ?? null;
    setManagerPerms(row);
  }, [permsQuery.data, store.manager_username]);
  const [showInactivate, setShowInactivate] = useState(false);
  const [inactiveReason, setInactiveReason] = useState("");
  const [removeMlLink, setRemoveMlLink] = useState(true);
  const [showRemoveMlLink, setShowRemoveMlLink] = useState(false);

  const planMutation = useMutation({
    mutationFn: (plan: string) => api.setStorePlan({ storeId: store.id, plan }),
    onSuccess: (_data, plan) => {
      queryClient.invalidateQueries({ queryKey: ["stores"] });
      queryClient.invalidateQueries({ queryKey: ["user-permissions", store.id] });
      setNotice(`Plano da loja agora é ${planName(plan)}.`);
    },
    onError: () => setNotice("Não foi possível trocar o plano agora."),
  });

  const invalidateAll = () => {
    queryClient.invalidateQueries({ queryKey: ["stores"] });
    queryClient.invalidateQueries({ queryKey: ["user-permissions"] });
  };
  const fail = (e: unknown) =>
    setError(
      e instanceof Error
        ? e.message
        : "Não foi possível concluir. Tente de novo.",
    );

  const passwordMutation = useMutation({
    mutationFn: async () =>
      await api.resetStoreManagerPassword({ storeId: store.id }),
    onSuccess: (data) => {
      invalidateAll();
      setError(null);
      setNotice(
        `Senha resetada agora para ${data.username}. A nova senha temporária é: ${data.senha_gerada} — entregue para ele anotar agora. A senha antiga não funciona mais, as sessões dele foram encerradas, nada foi enviado por e-mail e ele troca por uma definitiva no próximo acesso.`,
      );
    },
    onError: fail,
  });

  const accessLinkMutation = useMutation({
    mutationFn: async () =>
      await api.createStoreManagerAccessLink({ storeId: store.id }),
    onSuccess: (data) => {
      setError(null);
      setAccessLink(
        `${window.location.origin}/acesso#${encodeURIComponent(data.link_token)}`,
      );
      setNotice(
        `Link de acesso gerado para ${data.username}. Ele vale por 10 minutos, entra uma única vez sem senha e a sessão dura até 1 hora. Gerar outro link invalida este.`,
      );
    },
    onError: fail,
  });

  const managerMutation = useMutation({
    mutationFn: async () =>
      await api.saveStoreManager({
        storeId: store.id,
        username: managerName.trim().toLowerCase(),
        email: managerEmail.trim().toLowerCase(),
      }),
    onSuccess: (data) => {
      invalidateAll();
      setError(null);
      setManagerName(data.username);
      setManagerEmail(data.email);
      setEmailDraft(data.email);
      setNotice(
        data.senha_gerada
          ? `Super usuário cadastrado: ${data.username} · ${data.email}. A senha temporária dele é: ${data.senha_gerada} — avise para ele anotar agora: ela só aparece desta vez, ele troca no primeiro acesso e nada foi enviado por e-mail.`
          : `Super usuário cadastrado: ${data.username} · ${data.email}.`,
      );
    },
    onError: fail,
  });

  function handleRegisterManager(event: FormEvent) {
    event.preventDefault();
    if (!managerName.trim()) {
      setError("Digite o usuário do super usuário.");
      return;
    }
    if (!managerEmail.trim()) {
      setError(
        "O e-mail do super usuário é obrigatório para identificar o acesso dele.",
      );
      return;
    }
    setError(null);
    managerMutation.mutate();
  }

  const emailMutation = useMutation({
    mutationFn: async () =>
      await api.saveStoreManager({
        storeId: store.id,
        username: store.manager_username,
        email: emailDraft.trim().toLowerCase(),
      }),
    onSuccess: (data) => {
      invalidateAll();
      setError(null);
      setEmailDraft(data.email);
      setNotice(`E-mail do super usuário alterado para ${data.email}.`);
    },
    onError: fail,
  });

  function handleSaveEmail(event: FormEvent) {
    event.preventDefault();
    if (!emailDraft.trim()) {
      setError(
        "O e-mail do super usuário é obrigatório para identificar o acesso dele.",
      );
      return;
    }
    setError(null);
    emailMutation.mutate();
  }

  const permMutation = useMutation({
    mutationFn: async (vars: PermissionPatch) => await api.updateUserPermissions({ storeId: store.id, ...vars }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ["user-permissions"] });
    },
    onError: fail,
  });

  function toggleManagerPerm(def: (typeof PERMISSION_DEFS)[number]) {
    if (!managerPerms) return;
    const next = !managerPerms[def.key];
    setManagerPerms({ ...managerPerms, [def.key]: next });
    permMutation.mutate({
      username: managerPerms.username,
      [def.field]: next,
    });
  }

  const activeMutation = useMutation({
    mutationFn: async (vars: {
      active: boolean;
      reason?: string;
      removeMercadoLivreLink?: boolean;
    }) => await api.setStoreActive({ storeId: store.id, ...vars }),
    onSuccess: (data, vars) => {
      invalidateAll();
      queryClient.invalidateQueries({
        queryKey: ["ml-connection", store.id],
      });
      setError(null);
      setShowInactivate(false);
      setShowRemoveMlLink(false);
      setInactiveReason("");
      setNotice(
        vars.active
          ? "Conta reativada: o pessoal dela já consegue entrar de novo. Se o vínculo do Mercado Livre foi removido, ela cai na tela de vínculo e sincronização antes de usar o sistema."
          : data.ml_link_removed
            ? "Conta inativada e vínculo do Mercado Livre removido: o vendedor está liberado para vincular em outra loja."
            : "Conta inativada: ninguém entra nas publicações dela até você reativar. O vínculo do Mercado Livre foi mantido.",
      );
    },
    onError: fail,
  });

  const isOwnStore = store.manager_username === props.currentUsername;

  const inputClass =
    "w-full rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 py-2.5 text-sm";
  const labelClass =
    "block text-xs font-bold tracking-wide uppercase text-[var(--dim)]";

  return (
    <div>
      <button
        type="button"
        onClick={props.onBack}
        className="flex items-center gap-1.5 rounded-full border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm font-bold"
      >
        <ArrowLeft size={16} aria-hidden />
        Todas as contas
      </button>

      <div className="mt-4 flex items-center gap-3">
        {storeLogoSrc(store) ? (
          <img
            src={storeLogoSrc(store)!}
            alt={`Logo de ${store.name}`}
            width={LOGO_SIZE_PX}
            height={LOGO_SIZE_PX}
            className={LOGO_CLASS}
          />
        ) : null}
        <div className="min-w-0">
          <h2 className="truncate text-xl font-extrabold tracking-tight">
            {store.name}
          </h2>
          <p className="truncate text-sm text-[var(--dim)]">{store.tagline}</p>
        </div>
      </div>

      {notice ? (
        <p className="mt-4 rounded-lg bg-[var(--success-soft)] px-3 py-2.5 text-sm leading-relaxed text-[var(--success)] ">
          {notice}
        </p>
      ) : null}
      {error ? (
        <p className="mt-4 text-sm text-[var(--danger)]" role="alert">
          {error}
        </p>
      ) : null}

      <section
        aria-label="Super usuário de controle"
        className="mt-5 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4"
      >
        <h3 className="flex items-center gap-2 text-base font-extrabold">
          <ShieldCheck size={17} aria-hidden />
          Super usuário de controle
        </h3>
        {registered ? (
          <>
            <p className="mt-1.5 text-sm leading-relaxed text-[var(--dim)]">
              <strong className="text-[var(--text)]">
                {store.manager_username}
              </strong>{" "}
              é o administrador desta conta: a única pessoa que faz as
              liberações nela. Ele já está cadastrado, então aqui ficam
              só as informações dele: o nome dele não muda, ele não pode
              ser desativado — o que dá para fazer é corrigir o e-mail,
              se for necessário, e resetar a senha dele. Para bloquear o
              acesso, o que se desativa é a conta (a loja), na seção
              Administração da conta, aqui embaixo.
            </p>
            <p className="mt-2 flex flex-wrap items-center gap-x-1.5 gap-y-0.5 text-sm text-[var(--dim)]">
              <Mail size={15} aria-hidden className="shrink-0" />
              <span>E-mail cadastrado dele:</span>
              <strong className="break-all text-[var(--text)]">
                {store.manager_email}
              </strong>
            </p>
          </>
        ) : (
          <p className="mt-2 flex items-start gap-2 rounded-lg bg-[var(--warning-soft)] px-3 py-2.5 text-sm leading-relaxed text-[var(--warning)] ">
            <AlertTriangle size={16} aria-hidden className="mt-0.5 shrink-0" />
            <span>
              <strong>
                Esta conta ainda não tem o super usuário cadastrado.
              </strong>{" "}
              É só para esse caso que existe o cadastro abaixo: informe o
              usuário e o e-mail dele — o e-mail é obrigatório para
              identificar o acesso dele. Depois de
              cadastrado, o nome dele não muda mais: só o e-mail pode ser
              corrigido, e a senha pode ser resetada.
            </span>
          </p>
        )}
        {isOwnStore ? (
          <p className="mt-2 text-sm leading-relaxed text-[var(--dim)]">
            Nesta conta o super usuário é você mesmo — as liberações dela
            você faz direto, aqui embaixo.
          </p>
        ) : registered ? (
          <div className="mt-3 flex flex-col gap-2">
            <div className="rounded-lg bg-[var(--bg)] px-3 py-3">
              <p className="text-sm">
                <span className="text-[var(--dim)]">Usuário (login): </span>
                <strong>{store.manager_username}</strong>
                <span className="text-[var(--dim)]">
                  {" "}
                  — o nome do super usuário não pode ser trocado.
                </span>
              </p>
              <form onSubmit={handleSaveEmail} className="mt-3">
                <label htmlFor="manager-email-edit" className={labelClass}>
                  E-mail do super usuário (alterar só se for necessário)
                </label>
                <input
                  id="manager-email-edit"
                  {...FIELDS.saveStoreManager.email}
                  type="email"
                  inputMode="email"
                  value={emailDraft}
                  onChange={(e) => setEmailDraft(e.target.value)}
                  autoComplete="off"
                  autoCapitalize="none"
                  placeholder="nome@empresa.com"
                  className={`${inputClass} mt-1`}
                />
                <button
                  type="submit"
                  disabled={
                    emailMutation.isPending ||
                    emailDraft.trim().toLowerCase() ===
                      (store.manager_email ?? "")
                  }
                  className="mt-3 rounded-[var(--radius)] bg-[var(--accent)] px-3.5 py-2.5 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
                >
                  {emailMutation.isPending
                    ? "Salvando…"
                    : "Salvar novo e-mail"}
                </button>
              </form>
            </div>
            <div className="flex flex-wrap gap-2">
              <button
                type="button"
                disabled={passwordMutation.isPending}
                onClick={() => passwordMutation.mutate()}
                className="rounded-[var(--radius)] border border-[var(--border)] px-3.5 py-2 text-sm font-bold disabled:opacity-60"
              >
                Resetar a senha dele
              </button>
              <button
                type="button"
                disabled={accessLinkMutation.isPending}
                onClick={() => accessLinkMutation.mutate()}
                className="rounded-[var(--radius)] bg-[var(--accent)] px-3.5 py-2 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
              >
                {accessLinkMutation.isPending
                  ? "Gerando link…"
                  : "Gerar link de acesso único"}
              </button>
            </div>
            {accessLink ? (
              <div className="rounded-lg bg-[var(--bg)] px-3 py-3">
                <label
                  htmlFor="manager-access-link"
                  className={labelClass}
                >
                  Link de acesso único do super usuário
                </label>
                <input
                  id="manager-access-link"
                  readOnly
                  value={accessLink}
                  onFocus={(e) => e.currentTarget.select()}
                  className={`${inputClass} mt-1`}
                />
                <div className="mt-3 flex flex-wrap gap-2">
                  <button
                    type="button"
                    onClick={() =>
                      void navigator.clipboard.writeText(accessLink)
                    }
                    className="rounded-[var(--radius)] border border-[var(--border)] px-3.5 py-2 text-sm font-bold"
                  >
                    Copiar link
                  </button>
                  <a
                    href={accessLink}
                    target="_blank"
                    rel="noreferrer"
                    className="rounded-[var(--radius)] border border-[var(--border)] px-3.5 py-2 text-sm font-bold"
                  >
                    Abrir link
                  </a>
                  <button
                    type="button"
                    onClick={() => setAccessLink(null)}
                    className="rounded-[var(--radius)] border border-[var(--border)] px-3.5 py-2 text-sm font-bold"
                  >
                    Limpar
                  </button>
                </div>
              </div>
            ) : null}
            <p className="text-xs leading-relaxed text-[var(--dim)]">
              O link de acesso entra uma única vez como super usuário,
              sem senha, vale por 10 minutos e a sessão dura até 1
              hora. Resetar troca a senha na hora, sem aprovação e sem e-mail:
              uma nova senha temporária aparece aqui para você entregar
              a ele, a antiga para de funcionar e as sessões dele são
              encerradas. Ele troca por uma definitiva no próximo
              acesso. E não existe desativar o super usuário: para
              bloquear o acesso dele, inative a conta (a loja) na seção
              Administração da conta.
            </p>

          </div>
        ) : (
          <div className="mt-3 flex flex-col gap-2">
            <form
              onSubmit={handleRegisterManager}
              className="rounded-lg bg-[var(--bg)] px-3 py-3"
            >
              <p className="text-sm font-bold">
                Cadastrar o super usuário desta conta
              </p>
              <label htmlFor="manager-username" className={`${labelClass} mt-3`}>
                Usuário (login) do super usuário
              </label>
              <input
                id="manager-username"
                {...FIELDS.saveStoreManager.username}
                value={managerName}
                onChange={(e) => setManagerName(e.target.value)}
                autoComplete="off"
                autoCapitalize="none"
                placeholder="usuário do super usuário"
                className={`${inputClass} mt-1`}
              />
              <label htmlFor="manager-email" className={`${labelClass} mt-3`}>
                E-mail do super usuário (obrigatório)
              </label>
              <input
                id="manager-email"
                {...FIELDS.saveStoreManager.email}
                type="email"
                inputMode="email"
                value={managerEmail}
                onChange={(e) => setManagerEmail(e.target.value)}
                autoComplete="off"
                autoCapitalize="none"
                placeholder="nome@empresa.com"
                className={`${inputClass} mt-1`}
              />
              <button
                type="submit"
                disabled={managerMutation.isPending}
                className="mt-3 rounded-[var(--radius)] bg-[var(--accent)] px-3.5 py-2.5 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
              >
                {managerMutation.isPending
                  ? "Cadastrando…"
                  : "Cadastrar super usuário"}
              </button>
              <p className="mt-2 text-xs leading-relaxed text-[var(--dim)]">
                A senha temporária dele é gerada e aparece aqui uma
                única vez para você entregar a ele; nada é enviado por
                e-mail. Depois de cadastrado, o nome
                dele não muda mais — só o e-mail pode ser corrigido.
              </p>
            </form>
          </div>
        )}
      </section>

      <section
        aria-label="Plano da conta"
        className="mt-4 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4"
      >
        <h3 className="flex items-center gap-2 text-base font-extrabold">
          <ShieldCheck size={17} aria-hidden />
          Plano da conta: {planName(store.plan)}
        </h3>
        <p className="mt-1.5 text-sm leading-relaxed text-[var(--dim)]">
          Básico cadastra e puxa anúncios; Médio soma disputa de
          buy box e código de barras/EAN; Completo soma tudo de IA.
          Trocar reaplica as liberações do plano no super usuário —
          quem tinha função fora do novo plano perde na cascata.
        </p>
        <div className="mt-3 flex flex-wrap gap-2">
          {PLANS.map((plan) => (
            <button
              key={plan.id}
              type="button"
              disabled={planMutation.isPending || store.plan === plan.id}
              onClick={() => planMutation.mutate(plan.id)}
              className={`rounded-[var(--radius)] px-4 py-2.5 text-sm font-extrabold disabled:opacity-60 ${
                store.plan === plan.id
                  ? "bg-[var(--accent)] text-[var(--accent-ink)]"
                  : "border border-[var(--border)]"
              }`}
            >
              {plan.name}
              {store.plan === plan.id ? " (atual)" : ""}
            </button>
          ))}
        </div>
      </section>

      <section
        aria-label="Administração da conta"
        className="mt-4 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4"
      >
        <h3 className="flex items-center gap-2 text-base font-extrabold">
          <Lock size={17} aria-hidden />
          Administração da conta
        </h3>
        {store.active ? (
          <>
            <p className="mt-1.5 text-sm leading-relaxed text-[var(--dim)]">
              A conta está <strong className="text-[var(--text)]">ativa</strong>:
              o pessoal dela entra e trabalha normalmente. Inativar é uma
              decisão administrativa sua — por exemplo, por falta de
              pagamento: enquanto estiver inativada, ninguém entra nas
              publicações dela (as pessoas e os dados ficam guardados).
            </p>
            {showInactivate ? (
              <div className="mt-3 rounded-lg bg-[var(--bg)] px-3 py-3">
                <label htmlFor="inactive-reason" className={labelClass}>
                  Motivo da inativação (opcional)
                </label>
                <input
                  id="inactive-reason"
                  {...FIELDS.setStoreActive.reason}
                  value={inactiveReason}
                  onChange={(e) => setInactiveReason(e.target.value)}
                  placeholder="ex.: falta de pagamento"
                  className={`${inputClass} mt-1`}
                />
                {mlLinked ? (
                  <label className="mt-3 flex cursor-pointer items-start gap-2.5 rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 py-2.5 text-sm leading-relaxed">
                    <input
                      type="checkbox"
                      checked={removeMlLink}
                      onChange={(e) =>
                        setRemoveMlLink(e.target.checked)
                      }
                      className="mt-0.5 h-4 w-4 shrink-0"
                    />
                    <span>
                      <strong>
                        Remover também o vínculo do Mercado Livre
                        {mlNickname ? ` (${mlNickname})` : ""}
                      </strong>
                      <span className="block text-[var(--dim)]">
                        Libera esse vendedor para vincular em outra
                        loja. Se reativar esta conta depois, ela terá
                        de vincular e sincronizar de novo antes de
                        usar o sistema. Desmarque só se quiser manter
                        o vendedor preso a esta conta inativada.
                      </span>
                    </span>
                  </label>
                ) : null}
                <div className="mt-3 flex gap-2">
                  <button
                    type="button"
                    disabled={activeMutation.isPending}
                    onClick={() =>
                      activeMutation.mutate({
                        active: false,
                        reason: inactiveReason.trim() || undefined,
                        removeMercadoLivreLink:
                          mlLinked && removeMlLink,
                      })
                    }
                    className="rounded-[var(--radius)] bg-[var(--danger)] px-3.5 py-2 text-sm font-bold text-white disabled:opacity-60"
                  >
                    Inativar a conta
                  </button>
                  <button
                    type="button"
                    onClick={() => setShowInactivate(false)}
                    className="rounded-[var(--radius)] border border-[var(--border)] px-3.5 py-2 text-sm font-bold"
                  >
                    Cancelar
                  </button>
                </div>
              </div>
            ) : (
              <button
                type="button"
                onClick={() => setShowInactivate(true)}
                className="mt-3 text-sm font-bold text-[var(--danger)] underline underline-offset-2"
              >
                Inativar esta conta
              </button>
            )}
          </>
        ) : (
          <>
            <p className="mt-1.5 text-sm leading-relaxed text-[var(--danger)] ">
              <strong>Conta inativada</strong>
              {store.inactive_reason ? ` — ${store.inactive_reason}` : ""}.
              Ninguém entra nas publicações dela enquanto estiver assim.
            </p>
            {mlLinked ? (
              <div className="mt-3 rounded-lg bg-[var(--bg)] px-3 py-3">
                <p className="text-sm leading-relaxed">
                  Esta conta inativada ainda está vinculada ao
                  Mercado Livre
                  {mlNickname ? (
                    <>
                      {" "}
                      como <strong>{mlNickname}</strong>
                    </>
                  ) : null}
                  . Enquanto o vínculo existir, esse vendedor não
                  consegue vincular em outra loja.
                </p>
                {showRemoveMlLink ? (
                  <div className="mt-3 flex flex-wrap gap-2">
                    <button
                      type="button"
                      disabled={activeMutation.isPending}
                      onClick={() =>
                        activeMutation.mutate({
                          active: false,
                          reason: store.inactive_reason ?? undefined,
                          removeMercadoLivreLink: true,
                        })
                      }
                      className="rounded-[var(--radius)] bg-[var(--danger)] px-3.5 py-2 text-sm font-bold text-white disabled:opacity-60"
                    >
                      Remover vínculo e liberar vendedor
                    </button>
                    <button
                      type="button"
                      onClick={() => setShowRemoveMlLink(false)}
                      className="rounded-[var(--radius)] border border-[var(--border)] px-3.5 py-2 text-sm font-bold"
                    >
                      Cancelar
                    </button>
                  </div>
                ) : (
                  <button
                    type="button"
                    onClick={() => setShowRemoveMlLink(true)}
                    className="mt-2 text-sm font-bold text-[var(--danger)] underline underline-offset-2"
                  >
                    Remover vínculo do Mercado Livre
                  </button>
                )}
              </div>
            ) : null}
            <button
              type="button"
              disabled={activeMutation.isPending}
              onClick={() => activeMutation.mutate({ active: true })}
              className="mt-3 rounded-[var(--radius)] bg-[var(--accent)] px-3.5 py-2 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
            >
              Reativar a conta
            </button>
          </>
        )}
      </section>

      <section
        aria-label="Liberações do super usuário"
        className="mt-4 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4"
      >
        <h3 className="flex items-center gap-2 text-base font-extrabold">
          <ListChecks size={17} aria-hidden />
          Liberações do super usuário
        </h3>
        {registered ? (
          <p className="mt-1.5 text-sm leading-relaxed text-[var(--dim)]">
            As funções que você libera para{" "}
            <strong className="text-[var(--text)]">
              {store.manager_username}
            </strong>
            , o super usuário de controle desta conta — sem busca: ele é
            o único que você libera por aqui, e os interruptores dele
            estão logo abaixo. Toque em qualquer ponto de uma função
            para ligar ou desligar; cada mudança salva na hora. Se ele
            perder uma função, as liberações que ele fez dela dentro da
            conta caem junto.
          </p>
        ) : (
          <p className="mt-1.5 text-sm leading-relaxed text-[var(--dim)]">
            Esta conta ainda não tem super usuário cadastrado — cadastre
            ele na seção acima e as liberações dele aparecem aqui.
          </p>
        )}
        {!registered ? null : permsQuery.isPending || !managerPerms ? (
          <p className="mt-3 text-sm text-[var(--dim)]">
            Carregando liberações…
          </p>
        ) : (
          <div className="mt-2 flex flex-col divide-y divide-[var(--border)]">
            {PERMISSION_DEFS.map((def) => (
              <button
                key={def.key}
                type="button"
                role="switch"
                aria-checked={managerPerms[def.key]}
                aria-label={`${def.label} para o super usuário ${managerPerms.username}`}
                disabled={permMutation.isPending}
                onClick={() => toggleManagerPerm(def)}
                className="menu-item flex w-full touch-manipulation items-center justify-between gap-3 py-3 text-left enabled:cursor-pointer enabled:active:bg-[var(--bg)]"
              >
                <span className="min-w-0">
                  <span className="block text-sm font-semibold">
                    {def.label}
                  </span>
                  <span className="mt-0.5 block text-xs leading-relaxed text-[var(--dim)]">
                    {def.hint}
                  </span>
                </span>
                <span
                  aria-hidden
                  className={`relative h-10 w-[72px] shrink-0 rounded-full transition-colors ${
                    managerPerms[def.key]
                      ? "bg-[var(--success)]"
                      : "bg-[var(--neutral-soft)]"
                  }`}
                >
                  <span
                    className={`absolute top-1 h-8 w-8 rounded-full bg-white shadow transition-all ${
                      managerPerms[def.key] ? "left-9" : "left-1"
                    }`}
                  />
                </span>
              </button>
            ))}
          </div>
        )}
        {permMutation.error ? (
          <p className="mt-2 text-sm text-[var(--danger)]" role="alert">
            Não foi possível salvar a liberação. Tente de novo.
          </p>
        ) : null}
      </section>

      {registered ? (
        <section
          aria-label="Limites das funções do super usuário"
          className="mt-4 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4"
        >
          <h3 className="flex items-center gap-2 text-base font-extrabold">
            <SlidersHorizontal size={17} aria-hidden />
            Limites das funções do super usuário
          </h3>
          <div className="mt-3">
            <LimitsSettings
              key={`${photoLimit}|${photoLimitMax}|${aiThreshold}`}
              storeId={store.id}
              photoLimit={photoLimit}
              photoLimitMax={photoLimitMax}
              aiThreshold={aiThreshold}
              mode="admin"
              intro={`Limites desta conta que você, admin da ferramenta, define: o teto de fotos por anúncio (de 2 a 50) e o acerto mínimo da IA de visão. O super usuário de controle (${store.manager_username}) só mexe neles com a liberação de cada um — nas fotos, ele configura para menos que o teto; no índice da IA, ele altera o valor. São só desta conta — as outras contas têm os limites delas. Se ele perder uma função, as liberações que ele fez dela dentro da conta caem junto.`}
            />
          </div>
        </section>
      ) : null}

      <section
        aria-label="Limite de consultas ao Mercado Livre desta loja"
        className="mt-4 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4"
      >
        <h3 className="flex items-center gap-2 text-base font-extrabold">
          <SlidersHorizontal size={17} aria-hidden />
          Limite de consultas ao Mercado Livre desta loja
        </h3>
        <div className="mt-3">
          <RateLimitSettings
            key={`${store.ml_requests_per_second_override}|${store.ml_max_concurrent_override}`}
            mode="loja"
            storeId={store.id}
            storeName={store.name}
            requestsPerSecondOverride={
              store.ml_requests_per_second_override
            }
            maxConcurrentOverride={store.ml_max_concurrent_override}
          />
        </div>
      </section>
    </div>
  );
}
