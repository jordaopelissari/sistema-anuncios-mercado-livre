import { useState, type FormEvent } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { api } from "../../api/client";
import { ArrowRight, Building2, LogOut, Plus, Server } from "lucide-react";
import { AdminStoreDetail } from "./AdminStoreDetail";
import { AdminIntegrationPage } from "../integration/IntegrationPage";
import { LOGO_CLASS, LOGO_SIZE_PX, storeLogoSrc, type Store } from "../../lib/app-helpers";
import { PLANS, planName } from "../plans/plans";

export function AdminStoresPage(props: {
  stores: Store[];
  currentUsername: string;
  onLogout: () => void;
}) {
  const queryClient = useQueryClient();
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [showIntegration, setShowIntegration] = useState(false);
  const [showCreate, setShowCreate] = useState(false);
  const [companyName, setCompanyName] = useState("");
  const [ownerName, setOwnerName] = useState("");
  const [email, setEmail] = useState("");
  const [plan, setPlan] = useState("complete");
  const [temporaryPassword, setTemporaryPassword] = useState("");
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const createMutation = useMutation({
    mutationFn: () =>
      api.createStore({
        companyName: companyName.trim(),
        ownerName: ownerName.trim(),
        email: email.trim().toLowerCase(),
        plan,
        temporaryPassword: temporaryPassword || undefined,
      }),
    onSuccess: (data) => {
      queryClient.invalidateQueries({ queryKey: ["stores"] });
      setError(null);
      setShowCreate(false);
      setCompanyName("");
      setOwnerName("");
      setEmail("");
      setTemporaryPassword("");
      setNotice(
        `Empresa ${data.company_name} criada no plano ${planName(data.plan)}, já com a liberação de conectar o Mercado Livre para o super usuário ${data.email}. A senha temporária dele é: ${data.senha_gerada} — entregue para ele anotar agora e ele troca por uma definitiva no primeiro acesso. Depois é só ele entrar, abrir Configurações, Mercado Livre e conectar a conta vendedora.`,
      );
    },
    onError: (e) =>
      setError(
        e instanceof Error
          ? e.message
          : "Não foi possível criar a empresa. Tente de novo.",
      ),
  });
  function handleCreate(event: FormEvent) {
    event.preventDefault();
    if (companyName.trim().length < 2) {
      setError("Digite o nome da empresa.");
      return;
    }
    if (ownerName.trim().length < 2) {
      setError("Digite o nome do responsável pela empresa.");
      return;
    }
    if (!email.includes("@")) {
      setError("Digite um e-mail válido para o super usuário.");
      return;
    }
    if (temporaryPassword && temporaryPassword.length < 8) {
      setError(
        "A senha temporária precisa de pelo menos 8 caracteres, ou deixe o campo vazio para gerar uma.",
      );
      return;
    }
    setError(null);
    createMutation.mutate();
  }
  const selected =
    props.stores.find((s) => s.id === selectedId) ?? null;

  if (showIntegration) {
    return (
      <AdminIntegrationPage
        onBack={() => setShowIntegration(false)}
        onLogout={props.onLogout}
      />
    );
  }

  return (
    <>
      <div className="bg-[var(--header-bg)] text-[var(--header-text)]">
        <div className="mx-auto w-full max-w-5xl px-4 pt-safe pb-5">
          <div className="mt-4 flex items-center gap-3">
            <div className="min-w-0 flex-1">
              <p className="text-xs font-extrabold tracking-[0.18em] text-[var(--accent-strong)] uppercase">
                FarolML
              </p>
              <h1 className="mt-0.5 truncate text-lg leading-tight font-extrabold">
                Ferramenta de publicações
              </h1>
              <p className="truncate text-xs opacity-70">
                Administração das contas · pessoas e liberações, sem entrar
                nas publicações.
              </p>
            </div>
            <button
              type="button"
              onClick={() => setShowIntegration(true)}
              className="flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--header-border)] px-3 py-2 text-sm font-bold"
            >
              <Server size={16} aria-hidden />
              Integração
            </button>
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
        <div className="mx-auto w-full max-w-2xl">
          {selected ? (
            <AdminStoreDetail
              key={selected.id}
              store={selected}
              currentUsername={props.currentUsername}
              onBack={() => setSelectedId(null)}
            />
          ) : (
            <>
              <p className="text-sm leading-relaxed text-[var(--dim)]">
                Você gerencia as empresas da plataforma: cria a empresa
                já com o plano e o super usuário dela, faz as liberações
                dele (inclusive conectar o Mercado Livre), troca o plano
                e inativa ou reativa a conta. Você{" "}
                <strong className="text-[var(--text)]">
                  não tem acesso a elas por dentro
                </strong>{" "}
                — não vê produtos, preços nem o que cada conta vende; quem
                trabalha nas publicações é o pessoal de cada conta, e quem
                faz as liberações dos demais usuários dentro dela é o
                super usuário dela.
              </p>
              {notice ? (
                <p className="mt-4 rounded-lg bg-[var(--success-soft)] px-3 py-2.5 text-sm leading-relaxed text-[var(--success)]">
                  {notice}
                </p>
              ) : null}
              {error ? (
                <p className="mt-4 text-sm text-[var(--danger)]" role="alert">
                  {error}
                </p>
              ) : null}
              <button
                type="button"
                onClick={() => setShowCreate((value) => !value)}
                className="mt-4 flex items-center gap-1.5 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 text-sm font-extrabold text-[var(--accent-ink)]"
              >
                <Plus size={16} aria-hidden />
                Nova empresa
              </button>
              {showCreate ? (
                <form
                  onSubmit={handleCreate}
                  className="mt-3 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4"
                >
                  <h2 className="flex items-center gap-2 text-base font-extrabold">
                    <Building2 size={17} aria-hidden />
                    Criar empresa
                  </h2>
                  <p className="mt-1.5 text-sm leading-relaxed text-[var(--dim)]">
                    A empresa nasce ativa, com o plano escolhido e o super
                    usuário liberado para conectar o Mercado Livre. A
                    senha temporária dele: defina uma aqui ou deixe vazio
                    para o sistema gerar. Ele troca no primeiro acesso.
                  </p>
                  <label className="mt-3 block text-xs font-bold tracking-wide uppercase text-[var(--dim)]">
                    Nome da empresa
                    <input
                      value={companyName}
                      onChange={(e) => setCompanyName(e.target.value)}
                      placeholder="ex.: Auto Peças Exemplo"
                      className="mt-1 w-full rounded-lg border border-[var(--border)] bg-[var(--bg)] px-3 py-2.5 text-sm normal-case"
                    />
                  </label>
                  <label className="mt-3 block text-xs font-bold tracking-wide uppercase text-[var(--dim)]">
                    Responsável
                    <input
                      value={ownerName}
                      onChange={(e) => setOwnerName(e.target.value)}
                      placeholder="nome do super usuário"
                      className="mt-1 w-full rounded-lg border border-[var(--border)] bg-[var(--bg)] px-3 py-2.5 text-sm normal-case"
                    />
                  </label>
                  <label className="mt-3 block text-xs font-bold tracking-wide uppercase text-[var(--dim)]">
                    E-mail do super usuário
                    <input
                      type="email"
                      inputMode="email"
                      autoCapitalize="none"
                      value={email}
                      onChange={(e) => setEmail(e.target.value)}
                      placeholder="nome@empresa.com"
                      className="mt-1 w-full rounded-lg border border-[var(--border)] bg-[var(--bg)] px-3 py-2.5 text-sm normal-case"
                    />
                  </label>
                  <label className="mt-3 block text-xs font-bold tracking-wide uppercase text-[var(--dim)]">
                    Senha temporária do super usuário (opcional)
                    <input
                      type="password"
                      autoComplete="new-password"
                      value={temporaryPassword}
                      onChange={(e) => setTemporaryPassword(e.target.value)}
                      placeholder="vazio = gerar automaticamente"
                      className="mt-1 w-full rounded-lg border border-[var(--border)] bg-[var(--bg)] px-3 py-2.5 text-sm normal-case"
                    />
                  </label>
                  <label className="mt-3 block text-xs font-bold tracking-wide uppercase text-[var(--dim)]">
                    Plano
                    <select
                      value={plan}
                      onChange={(e) => setPlan(e.target.value)}
                      className="mt-1 w-full rounded-lg border border-[var(--border)] bg-[var(--bg)] px-3 py-2.5 text-sm normal-case"
                    >
                      {PLANS.map((item) => (
                        <option key={item.id} value={item.id}>
                          {item.name}
                        </option>
                      ))}
                    </select>
                  </label>
                  <button
                    type="submit"
                    disabled={createMutation.isPending}
                    className="mt-4 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 text-sm font-extrabold text-[var(--accent-ink)] disabled:opacity-60"
                  >
                    {createMutation.isPending
                      ? "Criando…"
                      : "Criar empresa e liberar"}
                  </button>
                </form>
              ) : null}
              {props.stores.length === 0 ? (
                <p className="mt-4 rounded-lg bg-[var(--bg)] px-3 py-2.5 text-sm leading-relaxed text-[var(--dim)]">
                  Nenhuma empresa cadastrada ainda. Crie a primeira pelo
                  botão Nova empresa.
                </p>
              ) : null}
              <div className="mt-4 flex flex-col gap-3">
                {props.stores.map((store) => (
                  <button
                    key={store.id}
                    type="button"
                    onClick={() => setSelectedId(store.id)}
                    aria-label={`Administrar a conta ${store.name}`}
                    className="card-clickable menu-item flex items-center gap-3 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-4 py-3.5 text-left"
                  >
                    {storeLogoSrc(store) ? (
                      <img
                        src={storeLogoSrc(store)!}
                        alt={`Logo de ${store.name}`}
                        width={LOGO_SIZE_PX}
                        height={LOGO_SIZE_PX}
                        className={LOGO_CLASS}
                      />
                    ) : null}
                    <span className="min-w-0 flex-1">
                      <span className="block truncate text-base font-extrabold">
                        {store.name}
                      </span>
                      <span className="block truncate text-xs text-[var(--dim)]">
                        {store.tagline}
                      </span>
                      <span className="mt-1 block text-xs text-[var(--dim)]">
                        {store.manager_email ? (
                          <>
                            Super usuário:{" "}
                            <strong className="text-[var(--text)]">
                              {store.manager_username}
                            </strong>
                            {` · ${store.manager_email}`} ·{" "}
                            {store.user_count} de {store.user_limit}{" "}
                            usuários
                          </>
                        ) : (
                          <>
                            <strong className="text-[var(--warning)] ">
                              Sem super usuário cadastrado
                            </strong>{" "}
                            · {store.user_count} usuários — abra a conta
                            para cadastrar o super usuário dela
                          </>
                        )}
                        {" "}
                        · Plano {planName(store.plan)}
                        {!store.active ? (
                          <strong className="text-[var(--danger)]">
                            {" "}
                            · CONTA INATIVADA
                            {store.inactive_reason
                              ? ` (${store.inactive_reason})`
                              : ""}
                          </strong>
                        ) : null}
                      </span>
                    </span>
                    <ArrowRight size={18} aria-hidden className="shrink-0" />
                  </button>
                ))}
              </div>
            </>
          )}
        </div>
      </main>
    </>
  );
}
