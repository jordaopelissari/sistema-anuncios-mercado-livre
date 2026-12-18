import { useState } from "react";
import { ArrowRight, LogOut, Server } from "lucide-react";
import { AdminStoreDetail } from "./AdminStoreDetail";
import { AdminIntegrationPage } from "../integracao/IntegrationPage";
import { LOGO_CLASS, LOGO_SIZE_PX, storeLogoSrc, type Store } from "../../lib/app-helpers";
import { planName } from "../planos/plans";

// The platform admin's home: the accounts of the publishing tool. He
// administers each account's people and releases — registering users,
// caring for the super user — WITHOUT seeing inside the account: no
// publications, no panel from the inside. Identity (login, registration,
// disabling) é trabalho do Keycloak, com redirecionamento; o admin só
// dispara a criação e recebe a senha gerada.
export function AdminStoresPage(props: {
  stores: Store[];
  currentUsername: string;
  onLogout: () => void;
}) {
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [showIntegration, setShowIntegration] = useState(false);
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
                A sua página é esta: você gerencia todas as aplicações da
                ferramenta — cadastra o super usuário de controle de cada
                conta (usuário e e-mail, sem busca: ele aparece direto na
                conta), faz as liberações dele (só as dele: banner,
                limites das funções e as demais funções) e faz o
                administrativo, como inativar uma conta por falta de
                pagamento. Você{" "}
                <strong className="text-[var(--text)]">
                  não tem acesso a elas por dentro
                </strong>{" "}
                — não vê produtos, preços nem o que cada conta vende; quem
                trabalha nas publicações é o pessoal de cada conta, e quem
                faz as liberações dos demais usuários dentro dela é o
                super usuário dela, uma pessoa só, na página própria dele.
                No sistema real, login,
                cadastro e desativação de usuários ficam no Keycloak, com
                redirecionamento; esta tela é o mock do MVP.
              </p>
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
