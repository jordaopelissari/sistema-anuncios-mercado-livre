import { useState, type FormEvent } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Check, Gauge, Loader2 } from "lucide-react";
import { api } from "../../api/client";

// Limites de consultas ao Mercado Livre — só o admin da plataforma
// edita. O limite principal é POR LOJA: quantas consultas cada loja
// pode fazer por segundo e quantas ao mesmo tempo, para uma loja não
// floodar a API nem prejudicar as outras (a cota do Mercado Livre é
// do aplicativo inteiro, compartilhada entre todas as lojas). Se a
// loja já usou o limite dentro daquele segundo, a próxima consulta
// espera na fila — a tela só fica mais lenta, sem erro.
//
// Dois lugares, um componente:
// - mode "padrao" (tela Integração do admin): o padrão que vale para
//   todas as lojas + o teto global de consultas simultâneas do
//   aplicativo.
// - mode "loja" (detalhe da loja no admin): ajuste individual daquela
//   loja; campo vazio = usa o padrão.
//
// Redis: com uma instância só da API o controle fica na memória e
// funciona sozinho. O Redis só é necessário quando a API roda em
// várias instâncias ao mesmo tempo — aí o estado do limite precisa
// ser compartilhado entre elas (Cache:Provider = Redis no servidor).

const inputClass =
  "w-full rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 py-2.5 text-sm";
const labelClass =
  "block text-xs font-bold tracking-wide uppercase text-[var(--dim)]";

function parseRate(value: string): number | null | undefined {
  const trimmed = value.trim().replace(",", ".");
  if (trimmed === "") return null;
  const parsed = Number(trimmed);
  if (!Number.isFinite(parsed) || parsed < 0.1 || parsed > 20)
    return undefined;
  return parsed;
}

function parseCount(
  value: string,
  max: number,
): number | null | undefined {
  const trimmed = value.trim();
  if (trimmed === "") return null;
  const parsed = Number(trimmed);
  if (!Number.isInteger(parsed) || parsed < 1 || parsed > max)
    return undefined;
  return parsed;
}

export function RateLimitSettings(
  props:
    | { mode: "padrao" }
    | {
        mode: "loja";
        storeId: string;
        storeName: string;
        requestsPerSecondOverride: number | null;
        maxConcurrentOverride: number | null;
      },
) {
  const queryClient = useQueryClient();
  const settingsQuery = useQuery({
    queryKey: ["settings", ""],
    queryFn: () => api.getSettings({}),
    enabled: props.mode === "padrao",
  });
  const limits = settingsQuery.data?.settings.ml_rate_limits;

  const [rps, setRps] = useState<string | null>(null);
  const [concurrent, setConcurrent] = useState<string | null>(null);
  const [globalConcurrent, setGlobalConcurrent] = useState<string | null>(
    null,
  );
  const [saved, setSaved] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const mutation = useMutation({
    mutationFn: async (vars: Parameters<typeof api.updateSettings>[0]) =>
      await api.updateSettings(vars),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ["settings"] });
      queryClient.invalidateQueries({ queryKey: ["stores"] });
      setSaved(true);
      setError(null);
    },
    onError: (e) =>
      setError(
        e instanceof Error
          ? e.message
          : "Não foi possível salvar os limites. Tente de novo.",
      ),
  });

  const rpsValue =
    rps ??
    (props.mode === "loja"
      ? props.requestsPerSecondOverride?.toString() ?? ""
      : limits?.requests_per_second_per_company?.toString() ?? "");
  const concurrentValue =
    concurrent ??
    (props.mode === "loja"
      ? props.maxConcurrentOverride?.toString() ?? ""
      : limits?.max_concurrent_per_company?.toString() ?? "");
  const globalValue =
    globalConcurrent ??
    limits?.max_concurrent_requests?.toString() ??
    "";

  function handleSave(event: FormEvent) {
    event.preventDefault();
    const parsedRps = parseRate(rpsValue);
    const parsedConcurrent = parseCount(concurrentValue, 16);
    if (parsedRps === undefined || parsedConcurrent === undefined) {
      setError(
        "Confira os valores: consultas por segundo entre 0,1 e 20; " +
          "consultas simultâneas de 1 a 16. Campo vazio usa o padrão.",
      );
      return;
    }
    setSaved(false);
    setError(null);
    if (props.mode === "loja") {
      mutation.mutate({
        storeId: props.storeId,
        mlRequestsPerSecondOverride: parsedRps,
        mlMaxConcurrentOverride: parsedConcurrent,
      });
      return;
    }
    const parsedGlobal = parseCount(globalValue, 32);
    if (parsedGlobal === undefined) {
      setError(
        "O teto global de consultas simultâneas precisa ser de 1 a 32. " +
          "Campo vazio usa o padrão.",
      );
      return;
    }
    mutation.mutate({
      mlRequestsPerSecondPerCompany: parsedRps,
      mlMaxConcurrentPerCompany: parsedConcurrent,
      mlMaxConcurrentRequests: parsedGlobal,
    });
  }

  if (props.mode === "padrao" && settingsQuery.isPending) {
    return (
      <p className="flex items-center gap-2 text-sm text-[var(--dim)]">
        <Loader2 size={16} aria-hidden className="animate-spin" />
        Carregando os limites…
      </p>
    );
  }

  return (
    <form onSubmit={handleSave} className="flex flex-col gap-4">
      <p className="text-sm leading-relaxed text-[var(--dim)]">
        {props.mode === "padrao" ? (
          <>
            O Mercado Livre limita quantas consultas o aplicativo pode
            fazer — passar do limite bloqueia todo mundo. Estes são os
            limites <strong className="text-[var(--text)]">por loja</strong>{" "}
            que valem para todas: se uma loja já usou o limite dentro
            daquele segundo, a próxima consulta dela espera na fila e a
            tela só fica um pouco mais lenta, sem erro. Uma loja não
            consegue floodar nem prejudicar as outras. Campo vazio usa o
            padrão do servidor (
            {limits?.default_requests_per_second_per_company ?? 2} por
            segundo, {limits?.default_max_concurrent_per_company ?? 2}{" "}
            simultâneas por loja,{" "}
            {limits?.default_max_concurrent_requests ?? 4} simultâneas no
            aplicativo inteiro).
          </>
        ) : (
          <>
            Ajuste só desta loja ({props.storeName}): se ela vende muito
            e precisa consultar mais rápido, suba aqui sem mexer nas
            outras. Campo vazio usa o padrão da plataforma. Se a loja já
            usou o limite dentro daquele segundo, a próxima consulta
            espera na fila — a tela só fica mais lenta, sem erro.
          </>
        )}
      </p>

      <div className="grid gap-4 sm:grid-cols-2">
        <div>
          <label htmlFor={`ml-rps-${props.mode}`} className={labelClass}>
            Consultas por segundo, por loja
          </label>
          <input
            id={`ml-rps-${props.mode}`}
            value={rpsValue}
            onChange={(e) => {
              setRps(e.target.value);
              setSaved(false);
            }}
            inputMode="decimal"
            placeholder={
              props.mode === "padrao"
                ? String(
                    limits?.default_requests_per_second_per_company ?? 2,
                  )
                : "padrão da plataforma"
            }
            className={`${inputClass} mt-1`}
          />
          <p className="mt-1 text-xs text-[var(--dim)]">
            Ritmo máximo de cada loja. Acima disso, espera na fila.
          </p>
        </div>
        <div>
          <label
            htmlFor={`ml-concurrent-${props.mode}`}
            className={labelClass}
          >
            Consultas simultâneas, por loja
          </label>
          <input
            id={`ml-concurrent-${props.mode}`}
            value={concurrentValue}
            onChange={(e) => {
              setConcurrent(e.target.value);
              setSaved(false);
            }}
            inputMode="numeric"
            placeholder={
              props.mode === "padrao"
                ? String(limits?.default_max_concurrent_per_company ?? 2)
                : "padrão da plataforma"
            }
            className={`${inputClass} mt-1`}
          />
          <p className="mt-1 text-xs text-[var(--dim)]">
            Quantas consultas da mesma loja podem estar em andamento ao
            mesmo tempo.
          </p>
        </div>
        {props.mode === "padrao" ? (
          <div>
            <label htmlFor="ml-global-concurrent" className={labelClass}>
              Consultas simultâneas do aplicativo inteiro
            </label>
            <input
              id="ml-global-concurrent"
              value={globalValue}
              onChange={(e) => {
                setGlobalConcurrent(e.target.value);
                setSaved(false);
              }}
              inputMode="numeric"
              placeholder={String(
                limits?.default_max_concurrent_requests ?? 4,
              )}
              className={`${inputClass} mt-1`}
            />
            <p className="mt-1 text-xs text-[var(--dim)]">
              Teto de segurança somando todas as lojas — é ele que
              protege a cota compartilhada do aplicativo no Mercado
              Livre.
            </p>
          </div>
        ) : null}
      </div>

      {props.mode === "padrao" ? (
        <p className="text-xs leading-relaxed text-[var(--dim)]">
          <Gauge size={13} aria-hidden className="mr-1 inline" />
          Com uma instância só da API, esse controle fica na memória e
          funciona sozinho. O Redis só entra quando a API roda em várias
          instâncias ao mesmo tempo: aí o estado do limite é
          compartilhado entre elas (configuração{" "}
          <code className="font-mono">Cache:Provider = Redis</code> no
          servidor). Sem Redis disponível, o sistema volta para a
          memória sem quebrar.
        </p>
      ) : null}

      {error ? (
        <p className="text-sm text-red-600" role="alert">
          {error}
        </p>
      ) : null}
      {saved ? (
        <p className="flex items-center gap-1.5 text-sm font-semibold text-emerald-600 dark:text-emerald-400">
          <Check size={15} aria-hidden /> Limites salvos — valem em até
          alguns segundos, sem reiniciar.
        </p>
      ) : null}
      <div>
        <button
          type="submit"
          disabled={mutation.isPending}
          className="rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
        >
          {mutation.isPending ? "Salvando…" : "Salvar limites"}
        </button>
      </div>
    </form>
  );
}
