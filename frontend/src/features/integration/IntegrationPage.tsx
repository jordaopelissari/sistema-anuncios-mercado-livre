import { useState } from "react";
import { useMutation, useQuery } from "@tanstack/react-query";
import {
  ArrowLeft,
  Check,
  Loader2,
  LogOut,
  RotateCcw,
  Server,
  ShieldCheck,
} from "lucide-react";
import { api } from "../../api/client";
import {
  API_BASE_URL_OVERRIDE_KEY,
  getApiBaseUrl,
  setApiBaseUrlOverride,
} from "../../lib/space-sdk/client";
import type {
  HandshakeStep,
  MercadoLivreTestUser,
} from "../../api/types";
import { resolveFileUrl } from "../../lib/photos";
import { RateLimitSettings } from "./RateLimitSettings";

const sessionPreloadedAssets = new Set<string>();

export function preloadSessionImage(url: string | null | undefined): void {
  if (!url || sessionPreloadedAssets.has(url)) return;
  sessionPreloadedAssets.add(url);
  void resolveFileUrl(url).then((src) => {
    if (!src) return;
    const img = new Image();
    img.src = src;
  });
}

const STEP_STATUS_STYLE: Record<
  HandshakeStep["status"],
  { label: string; className: string }
> = {
  ok: {
    label: "OK",
    className:
      "bg-[var(--success-soft)] text-[var(--success)] ",
  },
  mock: {
    label: "Mock",
    className:
      "bg-[var(--warning-soft)] text-[var(--warning)] ",
  },
  falhou: {
    label: "Falhou",
    className:
      "bg-[var(--danger-soft)] text-[var(--danger)] ",
  },
  pulado: {
    label: "Pulado",
    className:
      "bg-[var(--neutral-soft)] text-[var(--dim)] ",
  },
};

function HandshakeSteps(props: { steps: HandshakeStep[] }) {
  return (
    <ol className="mt-3 flex flex-col gap-2">
      {props.steps.map((step) => (
        <li
          key={step.key}
          className="flex items-start gap-2.5 rounded-lg border border-[var(--border)] px-3 py-2.5"
        >
          <span
            className={`mt-0.5 inline-flex shrink-0 items-center rounded-full px-2 py-0.5 text-xs font-bold ${
              STEP_STATUS_STYLE[step.status]?.className ??
              STEP_STATUS_STYLE.pulado.className
            }`}
          >
            {STEP_STATUS_STYLE[step.status]?.label ?? step.status}
          </span>
          <span className="min-w-0">
            <span className="block text-sm font-bold">{step.label}</span>
            <span className="block text-xs leading-relaxed text-[var(--dim)]">
              {step.detail}
            </span>
          </span>
        </li>
      ))}
    </ol>
  );
}

export function AdminIntegrationPage(props: {
  onBack: () => void;
  onLogout: () => void;
}) {
  const integrationQuery = useQuery({
    queryKey: ["integration"],
    queryFn: () => api.getIntegration(),
  });
  const integration = integrationQuery.data ?? null;

  const [baseUrlInput, setBaseUrlInput] = useState<string | null>(null);
  const [baseUrlSaved, setBaseUrlSaved] = useState(false);
  const [baseUrlError, setBaseUrlError] = useState<string | null>(null);

  const outboxQuery = useQuery({
    queryKey: ["system-outbox"],
    queryFn: () => api.getOutbox(),
    refetchInterval: 10000,
  });

  const statusMutation = useMutation({
    mutationFn: () => api.getSystemStatus(),
  });

  const [testUsers, setTestUsers] = useState<MercadoLivreTestUser[]>([]);
  const [testUserError, setTestUserError] = useState<string | null>(null);
  const [creatingTestUsers, setCreatingTestUsers] = useState(false);
  const [testUsersCopied, setTestUsersCopied] = useState(false);
  const [balanceUserId, setBalanceUserId] = useState("");
  const [balanceAmount, setBalanceAmount] = useState("20000");
  const [addingBalance, setAddingBalance] = useState(false);
  const [balanceMessage, setBalanceMessage] = useState<string | null>(null);
  const [balanceError, setBalanceError] = useState<string | null>(null);

  async function createTestUsers() {
    setCreatingTestUsers(true);
    setTestUserError(null);
    setTestUsersCopied(false);
    try {
      const seller = await api.createMercadoLivreTestUser("seller");
      setTestUsers((current) => [
        ...current.filter((user) => user.role !== "seller"),
        seller,
      ]);
      await new Promise((resolve) => window.setTimeout(resolve, 1100));
      const buyer = await api.createMercadoLivreTestUser("buyer");
      setTestUsers((current) => [
        ...current.filter((user) => user.role !== "buyer"),
        buyer,
      ]);
      setBalanceUserId(buyer.nickname.replace(/^TESTUSER/, ""));
    } catch {
      setTestUserError(
        "Não foi possível criar os usuários de teste agora. " +
          "Confira se a integração real está ligada e tente de novo " +
          "em instantes, sem repetir em sequência.",
      );
    } finally {
      setCreatingTestUsers(false);
    }
  }

  async function addTestUserBalance() {
    const userId = balanceUserId.trim();
    const amount = Number(balanceAmount.replace(",", "."));
    setBalanceMessage(null);
    setBalanceError(null);
    if (!/^\d+$/.test(userId)) {
      setBalanceError("Informe o ID numérico do comprador de teste.");
      return;
    }
    if (!Number.isFinite(amount) || amount < 100 || amount > 50000) {
      setBalanceError("O valor deve ficar entre R$ 100 e R$ 50.000.");
      return;
    }
    setAddingBalance(true);
    try {
      await api.addMercadoLivreTestUserBalance({ userId, amount });
      setBalanceMessage(
        "Saldo fictício adicionado. No checkout do comprador de teste, " +
          "pague com saldo do Mercado Pago (account_money).",
      );
    } catch (error) {
      const networkFailure =
        error instanceof TypeError ||
        (error instanceof Error &&
          /load failed|failed to fetch|network/i.test(error.message));
      setBalanceError(
        networkFailure
          ? "Resultado desconhecido: a conexão com a API caiu sem " +
              "resposta e o saldo pode ou não ter sido creditado. " +
              "Não repita a adição; confira o saldo do comprador de " +
              "teste no checkout antes de tentar de novo."
          : error instanceof Error && error.message
            ? error.message
            : "Não foi possível adicionar o saldo. Confira se o ID é " +
                "do comprador de teste e se um vendedor de teste deste " +
                "aplicativo está conectado a uma loja; não repita em sequência.",
      );
    } finally {
      setAddingBalance(false);
    }
  }

  async function copyTestUsers() {
    const text = testUsers
      .map(
        (user) =>
          `${user.role === "seller" ? "Vendedor" : "Comprador"}: ` +
          `${user.nickname} / ${user.email} / ${user.password}`,
      )
      .join("\n");
    await navigator.clipboard.writeText(text);
    setTestUsersCopied(true);
  }

  const effectiveBaseUrlQuery = useQuery({
    queryKey: ["api-base-url"],
    queryFn: () => getApiBaseUrl(),
  });
  const effectiveBaseUrl = effectiveBaseUrlQuery.data ?? null;
  const currentInput =
    baseUrlInput ?? effectiveBaseUrl ?? integration?.api_base_url ?? "";

  function saveBaseUrl() {
    const value = currentInput.trim();
    if (!value) {
      setBaseUrlError("Digite a base URL da API (ex.: http://localhost:5080).");
      return;
    }
    let parsed: URL;
    try {
      parsed = new URL(value);
    } catch {
      setBaseUrlError("Base URL inválida — use http://host:porta.");
      return;
    }
    if (parsed.protocol !== "http:" && parsed.protocol !== "https:") {
      setBaseUrlError("Base URL inválida — use http:// ou https://.");
      return;
    }
    setBaseUrlError(null);
    setApiBaseUrlOverride(parsed.origin);
    setBaseUrlSaved(true);
    window.setTimeout(() => window.location.reload(), 600);
  }

  function resetBaseUrl() {
    setApiBaseUrlOverride(null);
    try {
      window.localStorage.removeItem(API_BASE_URL_OVERRIDE_KEY);
    } catch {

    }
    setBaseUrlSaved(true);
    window.setTimeout(() => window.location.reload(), 600);
  }

  const inputClass =
    "w-full rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 py-2.5 font-mono text-sm";

  return (
    <>
      <div className="bg-[var(--header-bg)] text-[var(--header-text)]">
        <div className="mx-auto w-full max-w-5xl px-4 pt-safe pb-5">
          <div className="mt-4 flex items-center gap-3">
            <button
              type="button"
              onClick={props.onBack}
              aria-label="Voltar"
              className="flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--header-border)] px-3 py-2 text-sm font-bold"
            >
              <ArrowLeft size={16} aria-hidden />
              Voltar
            </button>
            <div className="min-w-0 flex-1">
              <h1 className="truncate text-lg leading-tight font-extrabold">
                Integração e ambiente
              </h1>
              <p className="truncate text-xs opacity-70">
                Backend real — sem dados simulados.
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

      <main className="mx-auto w-full max-w-5xl px-4 pt-6 pb-10">
        <div className="flex flex-col gap-5">
          <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-5">
            <h2 className="text-base font-extrabold">Base URL da API</h2>
            <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
              É aqui que o front aponta. Por padrão é{" "}
              <code className="font-mono font-bold text-[var(--text)]">
                http://localhost:5080
              </code>{" "}
              (do{" "}
              <code className="font-mono font-bold text-[var(--text)]">
                public/config.json
              </code>
              ). Para apontar para outra API — outro computador, outro
              ambiente — basta trocar aqui: a mudança vale na hora, sem
              rebuild e sem mexer no código.
            </p>

            <div className="mt-4">
              <label
                htmlFor="api-base-url"
                className="block text-xs font-bold tracking-wide uppercase text-[var(--dim)]"
              >
                Base URL atual
              </label>
              <input
                id="api-base-url"
                value={currentInput}
                onChange={(e) => {
                  setBaseUrlInput(e.target.value);
                  setBaseUrlSaved(false);
                }}
                placeholder="http://localhost:5080"
                autoCapitalize="none"
                spellCheck={false}
                className={`${inputClass} mt-1`}
              />
              <p className="mt-1.5 text-xs text-[var(--dim)]">
                Em uso agora:{" "}
                <code className="font-mono font-bold text-[var(--text)]">
                  {effectiveBaseUrl ?? "carregando…"}
                </code>
                {integration?.keycloak_url ? (
                  <>
                    {" "}
                    · Keycloak:{" "}
                    <code className="font-mono font-bold text-[var(--text)]">
                      {integration.keycloak_url}
                    </code>
                  </>
                ) : null}
                {integration ? (
                  <>
                    {" "}
                    · Redis:{" "}
                    <code className="font-mono font-bold text-[var(--text)]">
                      {integration.redis_enabled ? "ativo" : "desligado"}
                    </code>
                  </>
                ) : null}
              </p>
              {baseUrlError ? (
                <p className="mt-2 text-sm text-[var(--danger)]" role="alert">
                  {baseUrlError}
                </p>
              ) : null}
              {baseUrlSaved ? (
                <p className="mt-2 flex items-center gap-1.5 text-sm font-semibold text-[var(--success)] ">
                  <Check size={15} aria-hidden /> Salvo. Recarregando…
                </p>
              ) : null}
              <div className="mt-3 flex flex-wrap gap-2">
                <button
                  type="button"
                  onClick={saveBaseUrl}
                  className="rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 text-sm font-bold text-[var(--accent-ink)]"
                >
                  Salvar base URL
                </button>
                <button
                  type="button"
                  onClick={resetBaseUrl}
                  className="flex items-center gap-1.5 rounded-[var(--radius)] border border-[var(--border)] px-4 py-2.5 text-sm font-bold"
                >
                  <RotateCcw size={15} aria-hidden />
                  Voltar ao padrão (localhost)
                </button>
              </div>
            </div>
          </section>

          <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-5">
            <h2 className="text-base font-extrabold">
              Limites de consultas ao Mercado Livre
            </h2>
            <div className="mt-3">
              <RateLimitSettings mode="padrao" />
            </div>
          </section>

          <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-5">
            <h2 className="text-base font-extrabold">
              Fila de publicação (outbox)
            </h2>
            <p className="mt-1 text-sm text-[var(--dim)]">
              Últimos comandos ao Mercado Livre: status, tentativas,
              próxima tentativa e erro (inclusive 429). Atualiza a
              cada 10 segundos.
            </p>
            {outboxQuery.isLoading ? (
              <p className="mt-3 text-sm text-[var(--dim)]">
                Carregando fila…
              </p>
            ) : outboxQuery.isError ? (
              <p className="mt-3 text-sm font-semibold text-[var(--danger)]">
                Não foi possível ler a fila agora.
              </p>
            ) : (outboxQuery.data ?? []).length === 0 ? (
              <p className="mt-3 text-sm text-[var(--dim)]">
                Nenhum comando na fila ainda.
              </p>
            ) : (
              <ul className="mt-3 flex flex-col gap-2">
                {(outboxQuery.data ?? []).map((command) => (
                  <li
                    key={command.id}
                    className="rounded-lg border border-[var(--border)] px-3 py-2.5 text-xs"
                  >
                    <span className="font-bold">
                      {command.command_type}
                    </span>{" "}
                    ·{" "}
                    <span
                      className={
                        command.status === "dead"
                          ? "font-bold text-[var(--danger)]"
                          : command.status === "done"
                            ? "font-bold text-[var(--success)]"
                            : "font-bold text-[var(--warning)]"
                      }
                    >
                      {command.status}
                    </span>{" "}
                    · tentativas {command.attempts} · criado{" "}
                    {new Date(command.created_at).toLocaleString(
                      "pt-BR",
                    )}
                    {command.status === "pending" ? (
                      <>
                        {" "}
                        · próxima{" "}
                        {new Date(
                          command.next_attempt_at,
                        ).toLocaleString("pt-BR")}
                      </>
                    ) : null}
                    <span className="mt-1 block break-all text-[var(--dim)]">
                      empresa {command.company_id} · anúncio{" "}
                      {command.aggregate_id}
                    </span>
                    {command.last_error ? (
                      <span className="mt-1 block font-semibold text-[var(--danger)]">
                        {command.last_error.includes("429")
                          ? "Limite do Mercado Livre (429): "
                          : "Erro: "}
                        {command.last_error}
                      </span>
                    ) : null}
                  </li>
                ))}
              </ul>
            )}
          </section>

          <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-5">
            <h2 className="text-base font-extrabold">Status do sistema</h2>
            <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
              Testa a conexão com o backend: banco de dados, Keycloak, Redis
              e os dados de exemplo (seed).
            </p>
            <button
              type="button"
              onClick={() => statusMutation.mutate()}
              disabled={statusMutation.isPending}
              className="mt-3 flex items-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
            >
              {statusMutation.isPending ? (
                <Loader2 size={16} aria-hidden className="animate-spin" />
              ) : (
                <Server size={16} aria-hidden />
              )}
              {statusMutation.isPending ? "Testando…" : "Testar conexão"}
            </button>
            {statusMutation.data ? (
              <HandshakeSteps steps={statusMutation.data.steps} />
            ) : null}
            {statusMutation.isError ? (
              <p className="mt-2 text-sm text-[var(--danger)]">
                Não foi possível rodar o teste agora. Tente de novo.
              </p>
            ) : null}
          </section>

          <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-5">
            <h2 className="text-base font-extrabold">
              Usuários de teste do Mercado Livre
            </h2>
            <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
              Cria um vendedor e um comprador de teste pelo aplicativo,
              um de cada vez, sem pressa. As senhas aparecem só nesta
              tela, uma única vez: copie e guarde antes de sair. Eles
              só interagem entre si, sem dinheiro de verdade.
            </p>
            <button
              type="button"
              onClick={createTestUsers}
              disabled={creatingTestUsers}
              className="mt-3 flex items-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
            >
              {creatingTestUsers ? (
                <Loader2 size={16} aria-hidden className="animate-spin" />
              ) : null}
              {creatingTestUsers
                ? "Criando devagar…"
                : "Criar vendedor e comprador de teste"}
            </button>
            {testUserError ? (
              <p className="mt-2 text-sm text-[var(--danger)]" role="alert">
                {testUserError}
              </p>
            ) : null}
            {testUsers.length > 0 ? (
              <div className="mt-3 flex flex-col gap-2">
                {testUsers.map((user) => (
                  <div
                    key={user.role}
                    className="rounded-lg border border-[var(--border)] px-3 py-2.5 text-sm"
                  >
                    <span className="font-bold">
                      {user.role === "seller" ? "Vendedor" : "Comprador"}:{" "}
                    </span>
                    <code className="font-mono">{user.nickname}</code>
                    {user.email ? (
                      <>
                        {" · "}
                        <code className="font-mono">{user.email}</code>
                      </>
                    ) : null}
                    {" · senha "}
                    <code className="font-mono font-bold">
                      {user.password}
                    </code>
                  </div>
                ))}
                <div className="flex flex-wrap gap-2">
                  <button
                    type="button"
                    onClick={copyTestUsers}
                    className="rounded-[var(--radius)] border border-[var(--border)] px-4 py-2.5 text-sm font-bold"
                  >
                    {testUsersCopied ? "Copiado" : "Copiar credenciais"}
                  </button>
                  <button
                    type="button"
                    onClick={() => setTestUsers([])}
                    className="rounded-[var(--radius)] border border-[var(--border)] px-4 py-2.5 text-sm font-bold"
                  >
                    Limpar da tela
                  </button>
                </div>
              </div>
            ) : null}
            <div className="mt-5 border-t border-[var(--border)] pt-4">
              <h3 className="text-sm font-extrabold">
                Saldo fictício do comprador de teste
              </h3>
              <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
                Adiciona saldo do Mercado Pago ao comprador de teste para
                pagar com saldo da conta e aprovar a compra simulada, usando
                o token OAuth do vendedor de teste conectado a uma loja.
                Para comprador já criado, informe o ID numérico (o número
                após TESTUSER no apelido).
              </p>
              <div className="mt-3 grid gap-2 sm:grid-cols-[1fr_160px_auto]">
                <label className="text-sm font-bold">
                  ID do comprador de teste
                  <input
                    value={balanceUserId}
                    onChange={(event) =>
                      setBalanceUserId(event.target.value)
                    }
                    inputMode="numeric"
                    autoComplete="off"
                    className="mt-1 w-full rounded-[var(--radius)] border border-[var(--border)] bg-[var(--bg)] px-3 py-2.5 font-mono text-sm"
                    placeholder="ID numérico"
                  />
                </label>
                <label className="text-sm font-bold">
                  Valor fictício (R$)
                  <input
                    value={balanceAmount}
                    onChange={(event) =>
                      setBalanceAmount(event.target.value)
                    }
                    inputMode="decimal"
                    autoComplete="off"
                    className="mt-1 w-full rounded-[var(--radius)] border border-[var(--border)] bg-[var(--bg)] px-3 py-2.5 text-sm"
                  />
                </label>
                <button
                  type="button"
                  onClick={addTestUserBalance}
                  disabled={addingBalance}
                  className="self-end rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
                >
                  {addingBalance ? "Adicionando…" : "Adicionar saldo"}
                </button>
              </div>
              {balanceMessage ? (
                <p className="mt-2 text-sm text-[var(--ok)]" role="status">
                  {balanceMessage}
                </p>
              ) : null}
              {balanceError ? (
                <p className="mt-2 text-sm text-[var(--danger)]" role="alert">
                  {balanceError}
                </p>
              ) : null}
            </div>
          </section>

          <section className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-5">
            <h2 className="flex items-center gap-2 text-base font-extrabold">
              <ShieldCheck size={17} aria-hidden />
              Como o front conversa com o backend
            </h2>
            <ul className="mt-2 flex list-disc flex-col gap-1.5 pl-5 text-sm leading-relaxed text-[var(--dim)]">
              <li>
                Cada tela chama a sua rota REST (
                <code className="font-mono text-[var(--text)]">
                  /api/v1/ads
                </code>
                ,{" "}
                <code className="font-mono text-[var(--text)]">/api/v1/companies</code>
                ,{" "}
                <code className="font-mono text-[var(--text)]">
                  /api/settings
                </code>
                , …) — não existe mais uma única chamada para tudo.
              </li>
              <li>
                Cada requisição leva{" "}
                <code className="font-mono text-[var(--text)]">
                  Authorization: Bearer &lt;token do Keycloak&gt;
                </code>{" "}
                e o token antiforgery (
                <code className="font-mono text-[var(--text)]">
                  X-XSRF-TOKEN
                </code>
                ), pedido na abertura da sessão e guardado só em memória.
              </li>
              <li>
                O login é a página do Keycloak (realm MP-IA). Quem esqueceu
                a senha recebe o e-mail de recuperação do Keycloak.
              </li>
              <li>
                Os dados de exemplo (340 anúncios, 3 lojas, usuários e
                liberações) são o seed do banco — entram quando o compose
                sobe e ficam lá, sem depender do navegador.
              </li>
            </ul>
          </section>
        </div>
      </main>
    </>
  );
}
