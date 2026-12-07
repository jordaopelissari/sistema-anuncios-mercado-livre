import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { AlertTriangle } from "lucide-react";
import { api } from "../../api/client";

// Pending credential requests waiting for THIS user: the platform admin
// can ask to generate a new password for a store's super user, or — in
// an extremely exceptional case — to rename his login. Nothing changes
// until the super user himself approves here. Approving a password
// request generates a NEW password: its hash replaces his credential
// (the old password stops working) and, in mock mode, the generated
// password is shown to him right here, once — nothing is sent by
// e-mail; in the real system the endpoint generates and delivers it.
// Approving a login request renames the username everywhere.
export function CredentialApprovalCard(props: { username: string }) {
  const queryClient = useQueryClient();
  const query = useQuery({
    queryKey: ["credential-requests"],
    queryFn: () => api.listCredentialRequests({}),
  });
  const [done, setDone] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const mutation = useMutation({
    mutationFn: async (vars: { id: number; approve: boolean }) =>
      await api.resolveCredentialRequest(vars),
    onSuccess: (data, vars) => {
      queryClient.invalidateQueries({ queryKey: ["credential-requests"] });
      queryClient.invalidateQueries({ queryKey: ["stores"] });
      queryClient.invalidateQueries({ queryKey: ["user-permissions"] });
      setError(null);
      if (!vars.approve) {
        setDone("Solicitação recusada — nada foi alterado.");
      } else if (data.nova_senha) {
        // The generated password is shown ONCE, right here: only its
        // hash was kept (in the credential and in the mock JSON).
        setDone(
          `Nova senha gerada (mock): ${data.nova_senha} — anote agora. Ela não será mostrada de novo, a sua senha antiga não funciona mais e nada foi enviado por e-mail.`,
        );
      } else {
        setDone(
          "Solicitação aprovada e concluída. A nova senha foi gerada pelo endpoint do backend — no modo real é ele quem gera e entrega a senha.",
        );
      }
    },
    onError: (e) =>
      setError(
        e instanceof Error
          ? e.message
          : "Não foi possível responder à solicitação. Tente de novo.",
      ),
  });

  const pending = (query.data?.requests ?? []).filter(
    (r) => r.username === props.username && r.status === "aguardando_aprovacao",
  );

  if (pending.length === 0 && !done) return null;

  return (
    <section
      aria-label="Solicitações do administrador da ferramenta"
      className="mb-4 rounded-[var(--radius)] border border-amber-300 bg-amber-50 px-4 py-3.5 dark:border-amber-800 dark:bg-amber-950"
    >
      <p className="flex items-center gap-2 text-sm font-extrabold text-amber-900 dark:text-amber-100">
        <AlertTriangle size={16} aria-hidden />
        Solicitação do administrador da ferramenta
      </p>
      {done ? (
        <p className="mt-1.5 text-sm text-amber-900 dark:text-amber-100">
          {done}
        </p>
      ) : null}
      {error ? (
        <p className="mt-1.5 text-sm text-red-700 dark:text-red-300" role="alert">
          {error}
        </p>
      ) : null}
      <div className="mt-2 flex flex-col gap-3">
        {pending.map((req) => (
          <div key={req.id}>
            <p className="text-sm leading-relaxed text-amber-900 dark:text-amber-100">
              {req.kind === "senha" ? (
                <>
                  O administrador pediu para <strong>gerar uma nova senha</strong>{" "}
                  para o seu usuário. A senha atual não é trocada por ele: se
                  você aprovar, uma nova senha é gerada na hora, o hash da
                  sua senha é trocado (a senha atual para de funcionar) e —
                  no mock — a senha gerada aparece aqui na sua tela,
                  temporariamente, para você anotar. Nada é enviado por
                  e-mail.
                </>
              ) : (
                <>
                  Caso excepcional: o administrador pediu para{" "}
                  <strong>trocar o seu login</strong> de{" "}
                  <strong>{req.username}</strong> para{" "}
                  <strong>{req.new_username}</strong>. Se você aprovar, o novo
                  login vale em todas as contas onde você trabalha.
                </>
              )}
            </p>
            <div className="mt-2 flex gap-2">
              <button
                type="button"
                disabled={mutation.isPending}
                onClick={() => mutation.mutate({ id: req.id, approve: true })}
                className="rounded-[var(--radius)] bg-[var(--accent)] px-3.5 py-2 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
              >
                Aprovar
              </button>
              <button
                type="button"
                disabled={mutation.isPending}
                onClick={() => mutation.mutate({ id: req.id, approve: false })}
                className="rounded-[var(--radius)] border border-amber-400 px-3.5 py-2 text-sm font-bold text-amber-900 disabled:opacity-60 dark:text-amber-100"
              >
                Recusar
              </button>
            </div>
          </div>
        ))}
      </div>
    </section>
  );
}
