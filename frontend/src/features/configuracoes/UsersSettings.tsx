import { useEffect, useState, type FormEvent } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { AlertTriangle, Search, UserPlus } from "lucide-react";
import { api } from "../../api/client";
import { openPopupAtTop } from "../../components/shared";
import { AdminStoreDetail } from "../admin/AdminStoreDetail";
import { UserPermissionsOverlay } from "./UserPermissionsOverlay";
import { PERMISSION_DEFS, permissionSummary } from "./permission-defs";
import { FIELDS, type PermissionPatch, type UserPermissions } from "../../lib/app-helpers";
import { ScreenTutorial } from "../tutorial/ScreenTutorial";

// The users of ONE account (store) of the publishing tool, and what
// each one may do there — used INSIDE the account, on its
// Configurações page. Nobody is listed open: type the name in the
// search, the autocomplete suggests the matches, and clicking a name
// opens that user's releases in the overlay screen. Inside the
// account, only its super user of control makes releases (canManage)
// — he is the ONE person for that there — and he registers new users
// (canRegister), always with a required e-mail. The platform admin
// does NOT use this component: on his screen there is no search at
// all — the account's super user is shown directly with his own
// registration form and release switches (AdminStoreDetail), and the
// common users are listed read-only there. Mock for the MVP: the
// front is what enforces all of this.
export function UsersSettings(props: {
  storeId: string;
  users: UserPermissions[];
  userLimit: number;
  totalUsers: number;
  canManage: boolean;
  canRegister: boolean;
  // When set, ONLY this user's releases can be changed by the viewer —
  // the platform admin's case: he releases functions only to the store's
  // super user of control, never to the common users (their releases are
  // the super user's job, inside the account). "" means no restriction.
  editableUsername: string;
  // Explanation shown in the overlay when the user on screen is not the
  // editable one (see editableUsername).
  lockedNote: string;
  managerUsername: string;
  currentUsername: string;
  // Platform admin is a ROLE (realm role "admin"), never a literal
  // username: the two platform admins are otavio.admin/jordao.admin.
  isPlatformAdmin: boolean;
}) {
  const queryClient = useQueryClient();
  const [perms, setPerms] = useState<UserPermissions[]>(props.users);
  useEffect(() => {
    setPerms(props.users);
  }, [props.users]);
  const [query, setQuery] = useState("");
  const [suggestOpen, setSuggestOpen] = useState(false);
  const [selected, setSelected] = useState<string | null>(null);
  const [newName, setNewName] = useState("");
  const [newEmail, setNewEmail] = useState("");
  const [createError, setCreateError] = useState<string | null>(null);
  const [createdNote, setCreatedNote] = useState<string | null>(null);

  const invalidate = () => {
    queryClient.invalidateQueries({ queryKey: ["user-permissions"] });
    queryClient.invalidateQueries({ queryKey: ["stores"] });
  };

  const mutation = useMutation({
    mutationFn: async (vars: PermissionPatch) => await api.updateUserPermissions({ storeId: props.storeId, ...vars }),
    onSuccess: invalidate,
    onError: () => {},
  });

  const createMutation = useMutation({
    mutationFn: async (vars: { username: string; email: string }) =>
      await api.createUser({ storeId: props.storeId, ...vars }),
    onSuccess: (data) => {
      setNewName("");
      setNewEmail("");
      setCreateError(null);
      setCreatedNote(
        data.senha_gerada
          ? `Usuário ${data.username} cadastrado. A senha gerada dele é: ${data.senha_gerada} — avise para ele anotar agora: ela só aparece desta vez e nada foi enviado por e-mail.`
          : `Usuário ${data.username} cadastrado. Ele recebe as instruções de acesso pelo e-mail cadastrado.`,
      );
      invalidate();
      // Open the new user's releases right away so the releases can be
      // set (by the super user, when he is the one looking).
      setSelected(data.username);
    },
    onError: (error) =>
      setCreateError(
        error instanceof Error
          ? error.message
          : "Não foi possível cadastrar o usuário. Tente de novo.",
      ),
  });

  function toggle(
    user: UserPermissions,
    def: (typeof PERMISSION_DEFS)[number],
  ) {
    const next = !user[def.key];
    setPerms((prev) =>
      prev.map((u) =>
        u.username === user.username ? { ...u, [def.key]: next } : u,
      ),
    );
    mutation.mutate({ username: user.username, [def.field]: next });
  }

  const q = query.trim().toLowerCase();
  const suggestions = q
    ? perms.filter((u) => u.username.toLowerCase().includes(q))
    : [];
  const selectedUser = selected
    ? (perms.find((u) => u.username === selected) ?? null)
    : null;
  const atLimit = props.totalUsers >= props.userLimit;
  const iAmManager = props.currentUsername === props.managerUsername;
  const iAmPlatformAdmin = props.isPlatformAdmin;
  // The viewer may flip the switches of the user on screen only when he
  // manages releases at all AND — in the platform admin's case — the
  // user on screen is the one he releases to: the super user.
  const selectedEditable =
    selectedUser != null &&
    props.canManage &&
    (props.editableUsername === "" ||
      selectedUser.username === props.editableUsername);

  function openUser(username: string) {
    // Popups open at the TOP of the site (the system-wide two-beat
    // sequence): the page first glides up, and only when the glide
    // lands does the releases overlay open.
    openPopupAtTop(() => setSelected(username));
    setSuggestOpen(false);
    setQuery("");
  }

  function handleCreate(event: FormEvent) {
    event.preventDefault();
    const name = newName.trim().toLowerCase();
    if (!name) {
      setCreateError("Digite o nome do novo usuário.");
      return;
    }
    const email = newEmail.trim().toLowerCase();
    if (!email) {
      setCreateError(
        "O e-mail é obrigatório em todo cadastro — digite o e-mail do novo usuário.",
      );
      return;
    }
    setCreateError(null);
    createMutation.mutate({ username: name, email });
  }

  const inputClass =
    "w-full rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 py-2.5 text-sm";
  const labelClass =
    "block text-xs font-bold tracking-wide uppercase text-[var(--dim)]";

  return (
    <div aria-label="Usuários e liberações">
      <p className="text-sm leading-relaxed text-[var(--dim)]">
        {iAmPlatformAdmin ? (
          <>
            <strong className="text-[var(--text)]">
              Você é o admin da ferramenta
            </strong>{" "}
            — aqui você faz liberações somente para o super usuário de
            controle desta conta,{" "}
            <strong className="text-[var(--text)]">
              {props.managerUsername}
            </strong>
            : o banner, as fotos por anúncio, a porcentagem da IA e as
            demais funções dele (os limites ficam logo abaixo). Busque
            pelo nome dele e clique no nome para ligar ou desligar as
            funções dele. As liberações dos outros usuários são feitas
            por ele, dentro da conta — aqui você só acompanha as deles.
          </>
        ) : iAmManager ? (
          <>
            <strong className="text-[var(--text)]">
              Você é o super usuário de controle desta conta
            </strong>{" "}
            — o administrador dela: somente você faz as liberações aqui.
            Busque pelo nome do usuário e clique no nome dele: abre uma
            tela só com as liberações dele. Você também cadastra
            usuários novos nesta conta, dentro do limite dela.
          </>
        ) : (
          <>
            Quem faz as liberações nesta conta é o super usuário de
            controle dela,{" "}
            <strong className="text-[var(--text)]">
              {props.managerUsername}
            </strong>{" "}
            — somente ele. Busque pelo nome do usuário e clique no nome
            para ver o que está liberado para ele.
          </>
        )}{" "}
        A liberação é por usuário: um pode só olhar, o outro pode cadastrar
        e publicar, por exemplo. O banner da loja e a margem dos
        relatórios também são liberações; a cor (aparência) é liberada para
        todos.
      </p>

      <div className="mt-4 rounded-lg bg-[var(--bg)] px-3 py-3">
        <p className="text-sm font-bold">
          {props.managerUsername}{" "}
          <span className="font-semibold text-[var(--dim)]">
            · super usuário de controle desta conta
          </span>
        </p>
        <p className="mt-0.5 text-xs leading-relaxed text-[var(--dim)]">
          É o administrador desta conta da ferramenta de publicações: a
          única pessoa que faz as liberações nela.
          {props.managerUsername === props.currentUsername &&
          props.isPlatformAdmin
            ? " Nesta conta, o super usuário é o próprio admin da ferramenta."
            : ""}
        </p>
        <p className="mt-2 text-xs font-bold">
          {props.totalUsers} de {props.userLimit} usuários nesta conta
        </p>
      </div>

      {/* Search with autocomplete: type the name, click the suggestion,
          and that user's releases open in the overlay screen. The list
          only closes when the focus really leaves this whole block —
          never on a timer — so a tap/click on a suggestion always lands. */}
      <div
        className="relative mt-4"
        onBlur={(event) => {
          if (!event.currentTarget.contains(event.relatedTarget)) {
            setSuggestOpen(false);
          }
        }}
      >
        <label htmlFor="user-search" className={labelClass}>
          Buscar usuário para ver as liberações
        </label>
        <div className="relative mt-1">
          <Search
            size={16}
            aria-hidden
            className="pointer-events-none absolute top-1/2 left-3 -translate-y-1/2 text-[var(--dim)]"
          />
          <input
            id="user-search"
            value={query}
            onChange={(e) => {
              setQuery(e.target.value);
              setSuggestOpen(true);
            }}
            onFocus={() => setSuggestOpen(true)}
            autoComplete="off"
            autoCapitalize="none"
            placeholder="Digite o nome do usuário…"
            role="combobox"
            aria-expanded={suggestOpen && q.length > 0}
            aria-controls="user-suggestions"
            aria-label="Buscar usuário pelo nome"
            className={`${inputClass} pl-9`}
          />
        </div>
        {suggestOpen && q.length > 0 ? (
          <div
            id="user-suggestions"
            role="listbox"
            aria-label="Usuários encontrados"
            className="absolute inset-x-0 top-full z-40 mt-1.5 overflow-hidden rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] shadow-lg"
          >
            {suggestions.length === 0 ? (
              <p className="px-3 py-2.5 text-sm text-[var(--dim)]">
                Nenhum usuário com esse nome nesta conta.
              </p>
            ) : (
              suggestions.map((user) => (
                <button
                  key={user.username}
                  type="button"
                  role="option"
                  aria-selected={selected === user.username}
                  onClick={() => openUser(user.username)}
                  className="menu-item flex w-full touch-manipulation items-center justify-between gap-3 px-3 py-2.5 text-left"
                >
                  <span className="min-w-0">
                    <span className="block truncate text-sm font-bold">
                      {user.username}
                      {user.username === props.managerUsername ? (
                        <span className="font-semibold text-[var(--dim)]">
                          {" "}
                          · super usuário
                        </span>
                      ) : null}
                    </span>
                    <span className="block truncate text-xs text-[var(--dim)]">
                      {permissionSummary(user)}
                    </span>
                  </span>
                  <span className="shrink-0 text-xs font-bold text-[var(--dim)]">
                    Abrir liberações
                  </span>
                </button>
              ))
            )}
          </div>
        ) : null}
      </div>

      {/* Register a new user — platform admin only, and only until the
          account's user limit. */}
      {props.canRegister ? (
        atLimit ? (
          <p className="mt-4 flex items-start gap-2 rounded-lg bg-[var(--warning-soft)] px-3 py-2.5 text-sm leading-relaxed text-[var(--warning)] ">
            <AlertTriangle size={16} aria-hidden className="mt-0.5 shrink-0" />
            <span>
              <strong>
                Limite de {props.userLimit} usuários atingido nesta conta.
              </strong>{" "}
              Para cadastrar outro usuário, é preciso aumentar o limite
              desta conta — fale com o administrador da ferramenta.
            </span>
          </p>
        ) : (
          <form onSubmit={handleCreate} className="mt-5">
            <label htmlFor="new-user-name" className={labelClass}>
              Cadastrar novo usuário
            </label>
            <input
              id="new-user-name"
              {...FIELDS.createUser.username}
              value={newName}
              onChange={(e) => setNewName(e.target.value)}
              autoComplete="off"
              autoCapitalize="none"
              placeholder="nome do usuário"
              className={`${inputClass} mt-1`}
            />
            <label htmlFor="new-user-email" className={`${labelClass} mt-3`}>
              E-mail do novo usuário (obrigatório)
            </label>
            <input
              id="new-user-email"
              {...FIELDS.createUser.email}
              type="email"
              inputMode="email"
              value={newEmail}
              onChange={(e) => setNewEmail(e.target.value)}
              autoComplete="off"
              autoCapitalize="none"
              placeholder="nome@empresa.com"
              className={`${inputClass} mt-1`}
            />
            <button
              type="submit"
              disabled={createMutation.isPending}
              className="mt-3 flex items-center gap-1.5 rounded-[var(--radius)] bg-[var(--accent)] px-3.5 py-2.5 text-sm font-bold text-[var(--accent-ink)] disabled:opacity-60"
            >
              <UserPlus size={16} aria-hidden />
              {createMutation.isPending ? "Cadastrando…" : "Cadastrar"}
            </button>
            <p className="mt-1.5 text-xs leading-relaxed text-[var(--dim)]">
              O e-mail é obrigatório em todo cadastro. Ao cadastrar, uma
              senha é gerada para o usuário: ela aparece aqui, uma
              única vez, para você avisar a ele — e nada é enviado por
              e-mail. Ele começa só
              vendo os anúncios — as liberações são com o super usuário
              de controle desta conta.
            </p>
            {createdNote ? (
              <p className="mt-1.5 text-sm font-semibold text-[var(--success)] ">
                {createdNote}
              </p>
            ) : null}
            {createError ? (
              <p className="mt-1.5 text-sm text-[var(--danger)]" role="alert">
                {createError}
              </p>
            ) : null}
          </form>
        )
      ) : null}

      <ScreenTutorial storeId={props.storeId} tutorial="usuarios" />
      {selectedUser ? (
        <UserPermissionsOverlay
          user={selectedUser}
          canManage={selectedEditable}
          readOnlyNote={selectedEditable ? "" : props.lockedNote}
          pending={mutation.isPending}
          hasError={mutation.error != null}
          onToggle={toggle}
          onClose={() => setSelected(null)}
        />
      ) : null}
    </div>
  );
}
