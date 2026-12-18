import { useEffect, useRef, useState } from "react";
import { useMutation, useQuery, useQueryClient, keepPreviousData } from "@tanstack/react-query";
import { AlertTriangle, FileCode2, ListChecks, ListFilter, Lock, LogOut, Plus, RefreshCw, Search, MessageCircleQuestion, Settings, ShieldCheck, TrendingUp, X } from "lucide-react";
import { api } from "./api/client";
import { AguardePopup, BodyPortal, ComboSelect, ListPager, PagerPlaceholder, STAGES, SkeletonBlock, SkeletonCards, SortSelect, holdPagerInPlace, openPopupAtTop, pagerGoesUp, scrollToListTop, type Ad, type ListSort, type PaginationConfig, type PagerVia, type Stage } from "./components/shared";
import { AdminStoresPage } from "./features/admin/AdminStoresPage";
import { CredentialApprovalCard } from "./features/admin/CredentialApprovalCard";
import { AdCard } from "./features/anuncios/AdCard";
import { AdHtmlPreview } from "./features/anuncios/AdHtmlPreview";
import { adStoredDescription } from "./features/anuncios/ad-helpers";
import { CadastroModePicker, type CadastroMode } from "./features/cadastro/CadastroModePicker";
import { CadastroPage } from "./features/cadastro/CadastroPage";
import { CadastroRapidoPage } from "./features/cadastro/CadastroRapidoPage";
import { SettingsPage } from "./features/configuracoes/SettingsPage";
import { LandingPage } from "./features/inicio/LandingPage";
import { SignupPage } from "./features/planos/SignupPage";
import { LockedPlanCard } from "./features/planos/LockedPlanCard";
import type { PlanId } from "./features/planos/plans";
import { ThemeToggle, useAppearance } from "./components/ThemeToggle";
import { FarolAnimated } from "./components/FarolAnimated";
import { preloadSessionImage } from "./features/integracao/IntegrationPage";
import { ScreenTutorial } from "./features/tutorial/ScreenTutorial";
import { PriceAnalysisPage } from "./features/precos/PriceAnalysisPage";
import { QuestionsPage } from "./features/perguntas/QuestionsPage";
import { RepublishPage } from "./features/republicar/RepublishPage";
import { ReportsPage } from "./features/relatorios/ReportsPage";
import {
  handleKeycloakCallback,
  hasKeycloakCallback,
  logout as keycloakLogout,
  startKeycloakLogin,
} from "./lib/keycloak";
import { resetAntiforgeryToken, setUnauthorizedHandler } from "./lib/space-sdk/client";
import { DEFAULT_AD_TEMPLATE, DEFAULT_BANNER, LOGO_CLASS, LOGO_SIZE_PX, SESSION_KEY, bannerLogoSrc, BANNER_BAR_CLASS, buildAdHtml, permissionsFor, readSession, type AdTemplate, type Appearance, type Banner, type Page, type SessionUser, type StartField, type Store, type UserPermissions, type UserRole } from "./lib/app-helpers";

export function App() {
  const queryClient = useQueryClient();
  const [session, setSession] = useState<SessionUser | null>(() =>
    readSession(),
  );
  const [page, setPage] = useState<Page>(() =>
    readSession() ? "painel" : "inicio",
  );
  const [filter, setFilter] = useState<Stage | "todos">("todos");
  const [search, setSearch] = useState("");
  // The ad open on the cadastro page: an existing ad to edit, or null for a
  // brand-new one.
  const [cadastroAd, setCadastroAd] = useState<Ad | null>(null);
  // Mode chosen on the opening step of a NEW ad (fotos / código de
  // barras / SKU / busca no catálogo). Null while the choice has not
  // been made yet; the configured initial field is only the
  // pre-selected default there.
  const [cadastroMode, setCadastroMode] = useState<CadastroMode | null>(null);
  const [confirmDelete, setConfirmDelete] = useState<Ad | null>(null);
  // Plan picked on the home, carried into the public signup.
  const [signupPlan, setSignupPlan] = useState<PlanId>("medium");
  // The ad whose description is open in the "Ver descrição" modal.
  const [descriptionAd, setDescriptionAd] = useState<Ad | null>(null);

  const storeId = session?.storeId ?? null;
  // The store every store-scoped call defaults to (the user's own
  // store, or "uniao" while it is still resolving).
  const effectiveStoreId = storeId ?? "uniao";

  const storesQuery = useQuery({
    queryKey: ["stores"],
    queryFn: () => api.getStores(),
    // Authenticated endpoint: never runs on the public home or after
    // logout — without a token it only earned repeated 401s in the
    // console. Every other query here is gated the same way.
    enabled: !!session?.token,
  });
  const stores: Store[] = storesQuery.data?.stores ?? [];
  const currentStore: Store | null =
    stores.find((s) => s.id === storeId) ?? null;
  // The stores this user belongs to (the platform admin belongs to none —
  // he administers them all from the Lojas screen).
  const myStores: Store[] =
    session && session.role === "comum"
      ? stores.filter((s) => s.members.includes(session.username))
      : [];
  // The store's super user of control: the ONE person who makes the
  // releases in this store (and manages its defaults and limits).
  const isStoreManager =
    !!session &&
    !!currentStore &&
    currentStore.manager_username === session.username &&
    !currentStore.manager_disabled;


  // A config do ambiente (base URL da API, Keycloak, Redis) é só do
  // admin da plataforma, na tela Integração dele: o usuário da loja
  // (mesmo o super) não vê onde está o backend nem detalhe de infra,
  // então o painel nem busca essa informação.

  const bannerQuery = useQuery({
    queryKey: ["banner", storeId],
    queryFn: () => api.getBanner({ storeId: effectiveStoreId }),
    enabled: !!storeId,
  });
  const banner: Banner =
    bannerQuery.data?.banner ??
    (currentStore
      ? {
          store_id: currentStore.id,
          store_name: currentStore.name,
          tagline: currentStore.tagline,
          theme: currentStore.theme,
          logo: currentStore.logo,
          custom_logo_url: currentStore.custom_logo_url,
        }
      : DEFAULT_BANNER);
  const bannerLogo = bannerLogoSrc(banner);

  // O backend envia os assets e o front os guarda em cache na sessão
  // — pré-carrega o logo personalizado do banner uma vez, para as telas
  // renderizarem a partir do cache em vez de buscar de novo a cada tela.
  useEffect(() => {
    preloadSessionImage(banner.custom_logo_url);
  }, [banner.custom_logo_url]);

  // Callback do Keycloak: o Keycloak devolve ?code=…&state=… para a raiz
  // do front — troca o código pelo token e abre a sessão com
  // GET /api/auth/me. Sessões antigas (token do login por hash, que não
  // é um JWT do Keycloak) são descartadas na abertura.
  useEffect(() => {
    const saved = readSession();
    if (saved?.token && saved.token.split(".").length !== 3) {
      try {
        window.localStorage.removeItem(SESSION_KEY);
      } catch {
        // ignore
      }
      resetAntiforgeryToken();
      setSession(null);
      setPage("inicio");
      return;
    }
    if (!hasKeycloakCallback()) return;
    let cancelled = false;
    (async () => {
      const tokens = await handleKeycloakCallback();
      if (!tokens) {
        setPage("inicio");
        return;
      }
      // Guarda os tokens provisoriamente para o Bearer do /me funcionar.
      const provisional: SessionUser = {
        username: "",
        role: "comum",
        storeId: null,
        token: tokens.accessToken,
        refreshToken: tokens.refreshToken,
        expiresAt: tokens.expiresIn
          ? Date.now() + tokens.expiresIn * 1000
          : null,
        idToken: tokens.idToken,
      };
      try {
        window.localStorage.setItem(SESSION_KEY, JSON.stringify(provisional));
      } catch {
        // ignore
      }
      // Sessão (e Bearer) mudou: o antiforgery em cache, se houver, é de
      // outro usuário (ou anônimo) e daria 400 em toda escrita.
      resetAntiforgeryToken();
      try {
        const me = await api.getMe();
        if (cancelled) return;
        handleLoginSuccess({
          username: me.username,
          role: me.role,
          token: tokens.accessToken,
          refreshToken: tokens.refreshToken,
          expiresAt: provisional.expiresAt,
          idToken: tokens.idToken,
          storeId: me.store_id,
        });
      } catch {
        if (!cancelled) {
          try {
            window.localStorage.removeItem(SESSION_KEY);
          } catch {
            // ignore
          }
          resetAntiforgeryToken();
          setSession(null);
          setPage("inicio");
        }
      }
    })();
    return () => {
      cancelled = true;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const settingsQuery = useQuery({
    // The function limits inside the settings are per store, so the
    // query is keyed by the current store and asks for its limits.
    // Logged-out it never runs: the settings (including the appearance)
    // belong to the logged-in system only, never to the public home.
    queryKey: ["settings", storeId],
    queryFn: () => api.getSettings({ storeId: storeId ?? undefined }),
    enabled: !!session,
  });
  const startField: StartField =
    settingsQuery.data?.settings.cadastro_start_field ?? "fotos";
  // Appearance is the person's own choice on this device (the
  // sun/moon toggle in the top bar), dark by default — no longer a
  // Configurações/admin setting.
  const [appearance, toggleAppearance] = useAppearance();
  const adTemplate: AdTemplate =
    settingsQuery.data?.settings.ad_template ?? DEFAULT_AD_TEMPLATE;
  const salesFeePercent: number =
    settingsQuery.data?.settings.sales_fee_percent ?? 17;
  const photoLimit: number =
    settingsQuery.data?.settings.photo_limit_per_ad ?? 50;
  const photoLimitMax: number =
    settingsQuery.data?.settings.photo_limit_max ?? 50;
  const aiThreshold: number =
    settingsQuery.data?.settings.ai_confidence_threshold ?? 0.65;
  const paginationConfig: PaginationConfig =
    settingsQuery.data?.settings.pagination ?? {
      page_size: 10,
      price_page_size: 10,
      report_page_size: 10,
      republish_page_size: 10,
      catalog_page_size: 5,
    };
  const pageSize = (
    [10, 20, 50].includes(paginationConfig.page_size)
      ? paginationConfig.page_size
      : 10
  ) as 10 | 20 | 50;
  // The price-analysis list's OWN page size (5, 10 or 15) — a separate
  // setting from the cards list's, edited together with it in the
  // "Paginações" section of Configurações.
  const pricePageSize = (
    [5, 10, 15].includes(paginationConfig.price_page_size)
      ? paginationConfig.price_page_size
      : 10
  ) as 5 | 10 | 15;
  // The reports list's OWN page size (10, 20 or 50), a third separate
  // setting in the same "Paginações" section — it only reaches the
  // screen for whoever holds the view_reports release, like the
  // reports themselves.
  const reportPageSize = (
    [10, 20, 50].includes(paginationConfig.report_page_size ?? 10)
      ? (paginationConfig.report_page_size ?? 10)
      : 10
  ) as 10 | 20 | 50;
  // The bulk-republish queue's OWN page size (10, 20 or 50), a fourth
  // separate setting in the same "Paginações" section — also the
  // batch size of each republication round, since the queue is
  // worked one page at a time. It only reaches the screen for
  // whoever holds the edit_identity release, like the republish
  // function itself.
  const republishPageSize = (
    [10, 20, 50].includes(paginationConfig.republish_page_size ?? 10)
      ? (paginationConfig.republish_page_size ?? 10)
      : 10
  ) as 10 | 20 | 50;
  // The catalog sheet search's OWN page size (5, 10 or 15): the
  // search always asks the backend for one page, never everything.
  const catalogPageSize = (
    [5, 10, 15].includes(paginationConfig.catalog_page_size ?? 5)
      ? (paginationConfig.catalog_page_size ?? 5)
      : 5
  ) as 5 | 10 | 15;

  // A lista de cards do painel é paginada NO SERVIDOR: o front pede
  // só os elementos da página atual (offset + limit, com a etapa e a
  // busca aplicadas no backend), nunca a lista inteira. O tamanho da
  // página vem da configuração de paginação (10, 20 ou 50).
  const [adsPage, setAdsPage] = useState(0);
  // The cards list's organizer — the same SortSelect dropdown every
  // list has (see ListSort in components/shared): recentes / preço /
  // nome, applied by the server before the page slice, so the order
  // holds across the whole list.
  const [cardsSort, setCardsSort] = useState<ListSort>("recentes");
  // Scroll anchor of the cards list: the search/filters block right
  // above it — the ONLY landing a page change ever scrolls to (see
  // pagerGoesUp in components/shared); every other choice changes
  // the page in place.
  const cardsTopRef = useRef<HTMLDivElement | null>(null);
  // NO glow at the top, on purpose: an earlier version flashed
  // the store banner and the search block (a yellow highlight
  // swelling and fading) when the view arrived up by the logo —
  // first fired from the pager, then from the scroll reaching
  // the top. Both read as the menu blinking for no reason when
  // clicking buttons, so the flash is gone for good: arriving at
  // the top is plain, and the only motions left are the smooth
  // scroll glide itself and the screens' enter transition.
  // Screen transition: every change of page remounts the screen root
  // under a fresh key with an enter animation — forward navigation
  // slides in from the right; arriving at the Painel or the Início
  // (the Voltar buttons' destination) slides in from the left, like
  // a native back gesture.
  const [pageAnim, setPageAnim] = useState<{
    key: number;
    dir: "fwd" | "back";
  }>({ key: 0, dir: "fwd" });
  const prevPageRef = useRef(page);
  useEffect(() => {
    if (prevPageRef.current === page) return;
    const back = page === "painel" || page === "inicio";
    prevPageRef.current = page;
    setPageAnim((a) => ({ key: a.key + 1, dir: back ? "back" : "fwd" }));
  }, [page]);
  const pageAnimClass =
    pageAnim.dir === "back" ? "page-enter-back" : "page-enter";
  const adsQuery = useQuery({
    queryKey: ["ads", storeId, adsPage, pageSize, filter, search, cardsSort],
    queryFn: () =>
      api.listAds({
        storeId: effectiveStoreId,
        offset: adsPage * pageSize,
        limit: pageSize,
        ...(filter !== "todos" ? { stage: filter } : {}),
        ...(search.trim() ? { search: search.trim() } : {}),
        sort: cardsSort,
      }),
    // While the next page is on its way, the previous page's cards
    // and total stay on screen: without this, `data` went undefined
    // mid-flight and the list collapsed to a bare "Carregando…"
    // line — the height collapse that clamped the scroll up and
    // flashed the top of the site on desktop. The loading treatment
    // below (skeleton + "Aguarde") then only ever shows on the
    // FIRST load, when there is no previous page to hold.
    placeholderData: keepPreviousData,
    enabled: !!storeId,
  });

  // Entering the home screen (Painel) runs a FRESH search of the
  // ads: the "Republicar identidade" button only exists when there
  // ARE ads to republish, and that verdict (template_outdated) is
  // computed by the backend — so with a cached list the button
  // would not appear after changing the identity in Configurações
  // and coming back, and the cards' badges would keep the old
  // verdict. The App never unmounts between screens, so arrival
  // here is what re-checks. The very first load is already a
  // fetch — this only re-runs once the list has data and the
  // screen is (re)entered.
  useEffect(() => {
    if (page === "painel" && storeId && adsQuery.data) {
      void adsQuery.refetch();
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [page, storeId]);

  // Os Relatórios precisam de TODOS os anúncios (não só da página):
  // uma consulta separada, sem offset/limit, só quando a tela abre.
  const reportsAdsQuery = useQuery({
    queryKey: ["ads-all", storeId],
    queryFn: () => api.listAds({ storeId: effectiveStoreId }),
    enabled: !!storeId && page === "relatorios",
  });

  // Mudou a etapa, a busca, a ordem, a loja ou o tamanho da página:
  // volta para a primeira página (offset 0).
  useEffect(() => {
    setAdsPage(0);
  }, [filter, search, cardsSort, storeId, pageSize]);

  const permissionsQuery = useQuery({
    queryKey: ["user-permissions", storeId],
    queryFn: () => api.getUserPermissions({ storeId: effectiveStoreId }),
    enabled: !!storeId,
  });
  const userPermissions: UserPermissions[] =
    permissionsQuery.data?.users ?? [];
  const userLimit: number = permissionsQuery.data?.user_limit ?? 10;
  const totalUsers: number =
    permissionsQuery.data?.total_users ?? userPermissions.length;

  // Capabilities of the logged-in user in the CURRENT store. The platform
  // admin does not work inside a store — he administers them. Each common
  // user gets only what the store's super user released for THAT user in
  // that store (the same person can have different releases per store).
  // The cadastro padrão and the function limits belong to the store's
  // super user; the banner and the reports margin are releasable
  // functions (edit_banner / edit_margin); the appearance (cor) is open
  // to everyone. Mock enforcement: front-end only.
  const isAdmin = session?.role === "admin";
  const myPermissions = session
    ? permissionsFor(userPermissions, session.username)
    : null;
  const canCreate = isAdmin || (myPermissions?.create_ads ?? false);
  const canPublish = isAdmin || (myPermissions?.publish_ads ?? false);
  const canChangePrice = isAdmin || (myPermissions?.change_price ?? false);
  const canEditIdentity = isAdmin || (myPermissions?.edit_identity ?? false);
  const canEditBanner = isAdmin || (myPermissions?.edit_banner ?? false);
  const canEditMargin = isAdmin || (myPermissions?.edit_margin ?? false);
  const canValidatePrice =
    isAdmin || (myPermissions?.validate_price ?? false);
  // The reports are a RELEASED function (unlike seeing the ads, which
  // is for everyone): the Relatórios button and page only exist for
  // whoever holds the view_reports release.
  const canViewReports = isAdmin || (myPermissions?.view_reports ?? false);
  // Buyer questions: answering and using the AI suggestion are
  // SEPARATE releases; the Central de Perguntas exists for whoever
  // holds either one (the server re-checks both on write).
  const canAnswerQuestions =
    isAdmin || (myPermissions?.answer_questions ?? false);
  const canUseAnswerSuggestion =
    isAdmin || (myPermissions?.use_answer_suggestion ?? false);
  const canSeeQuestions = canAnswerQuestions || canUseAnswerSuggestion;
  // Plan doors (basic/medium/complete): barcode/EAN and the catalog
  // dispute enter at medium, photo-with-AI only at complete. Above
  // the plan the function shows LOCKED with the upgrade invite —
  // it never just disappears.
  const currentPlan = currentStore?.plan ?? "complete";
  const canUseBarcode = isAdmin || (myPermissions?.use_barcode_lookup ?? false);
  const canUseCatalogDispute =
    isAdmin || (myPermissions?.use_catalog_dispute ?? false);
  const canUseAiPhoto = isAdmin || (myPermissions?.use_ai_photo ?? false);
  const pendingQuestionsQuery = useQuery({
    queryKey: ["questions-pending", storeId],
    queryFn: () =>
      api.listQuestions({
        storeId: effectiveStoreId,
        status: "pending",
        offset: 0,
        limit: 1,
      }),
    enabled: !!storeId && canSeeQuestions,
  });
  const pendingQuestions = pendingQuestionsQuery.data?.pending ?? 0;
  // Republishing in bulk with the new identity is NOT a new release:
  // it rides on the identity release itself — whoever may change the
  // visual identity (edit_identity) gets the "Republicar com nova
  // identidade" function; without the release, neither the header
  // button nor the queue page exists.
  const canRepublish = canEditIdentity;

  // The number on the "Republicar identidade" button is SEARCHED
  // on its own (getRepublishCount), not derived from the cached ads
  // list: that count moves two ways — the identity changes in
  // Configurações, or an ad is moved into Publicado — and either
  // way the list fetched earlier would keep the old value, so the
  // button would not appear (or would show a stale number) when
  // coming back to the home screen. Entering the Painel re-runs
  // this search, like the ads search above; the button below falls
  // back to the page on screen's own flags only while the count
  // search has not answered yet.
  const outdatedCountQuery = useQuery({
    queryKey: ["republish-count", storeId],
    queryFn: () =>
      api.getRepublishCount({ storeId: effectiveStoreId }),
    enabled: !!storeId && canRepublish,
  });
  useEffect(() => {
    if (page === "painel" && storeId && outdatedCountQuery.data) {
      void outdatedCountQuery.refetch();
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [page, storeId]);


  // The appearance toggle applies data-appearance on <html> itself
  // (see useAppearance): home and panel share the same tokens, and
  // the choice survives logout — it belongs to the device.

  // Route guard: the public home only when logged out, the logged-in
  // area only with an active session (any registered user). There is
  // no login page anymore — entering goes straight to Keycloak SSO.
  useEffect(() => {
    if (!session && page !== "inicio" && page !== "assinar") {
      setPage("inicio");
    }
    if (session && (page === "inicio" || page === "assinar")) {
      setPage("painel");
    }
  }, [session, page]);

  function persistSession(user: SessionUser) {
    try {
      window.localStorage.setItem(SESSION_KEY, JSON.stringify(user));
    } catch {
      // storage unavailable — session lasts for this mount only
    }
    // Sessão (e Bearer) mudou: descarta o antiforgery em cache, que é
    // amarrado ao usuário que o gerou — senão a próxima escrita dá 400.
    resetAntiforgeryToken();
    setSession(user);
  }

  function handleLoginSuccess(user: {
    username: string;
    role: UserRole;
    token: string | null;
    refreshToken?: string | null;
    expiresAt?: number | null;
    idToken?: string | null;
    storeId?: string | null;
  }) {
    // The platform admin has no store. A common user belongs to exactly
    // ONE store — usernames are unique across the whole tool, like an
    // e-mail — so he enters his store directly and never picks between
    // stores. A loja vem do /me (atributo `loja` do Keycloak); se ainda
    // não chegou, a lista de lojas resolve e o auto-entry abaixo o leva
    // para a loja dele assim que ela chega.
    let sid: string | null = user.storeId ?? null;
    if (!sid && user.role === "comum") {
      const mine = stores.filter((s) => s.members.includes(user.username));
      if (mine.length === 1) sid = mine[0]?.id ?? null;
    }
    persistSession({
      username: user.username,
      role: user.role,
      storeId: sid,
      token: user.token,
      refreshToken: user.refreshToken ?? null,
      expiresAt: user.expiresAt ?? null,
      idToken: user.idToken ?? null,
    });
    setPage("painel");
  }

  // Entering the system goes straight to Keycloak SSO — no
  // intermediate page. A failed redirect leaves the user on the
  // public home.
  function handleEnterSystem() {
    startKeycloakLogin().catch((error: unknown) => {
      console.error("Could not open the Keycloak login page.", error);
    });
  }

  // Auto-entry: a common user enters his ONE store directly once the
  // store list has loaded (the login may have happened before it
  // arrived).
  useEffect(() => {
    if (
      session &&
      session.role === "comum" &&
      !session.storeId &&
      storesQuery.data &&
      myStores.length === 1
    ) {
      chooseStore(myStores[0]?.id ?? null);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [session, storesQuery.data, myStores.length]);

  // A saved session pointing at a store the user does NOT belong to
  // (e.g. from when a username could sit in two stores) is dropped:
  // the auto-entry above then lands him in his own store.
  useEffect(() => {
    if (
      session &&
      session.role === "comum" &&
      session.storeId &&
      storesQuery.data &&
      currentStore &&
      !currentStore.members.includes(session.username)
    ) {
      chooseStore(null);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [session, storesQuery.data, currentStore?.id]);

  function chooseStore(id: string | null) {
    if (!session) return;
    persistSession({ ...session, storeId: id });
    setPage("painel");
  }

  // Sessão expirada (401 definitivo, refresh falhou): limpa tudo e
  // volta para a home pública UMA vez. Sem isso, as queries em cache
  // continuavam chamando a API sem token válido e o console enchia
  // de 401 repetido na página principal.
  const unauthorizedHandledRef = useRef(false);
  useEffect(() => {
    setUnauthorizedHandler(() => {
      if (unauthorizedHandledRef.current) return;
      unauthorizedHandledRef.current = true;
      try {
        window.localStorage.removeItem(SESSION_KEY);
      } catch {
        // ignore
      }
      resetAntiforgeryToken();
      void queryClient.cancelQueries();
      queryClient.clear();
      setSession(null);
      setPage("inicio");
    });
    return () => setUnauthorizedHandler(null);
  }, [queryClient]);
  useEffect(() => {
    if (session?.token) unauthorizedHandledRef.current = false;
  }, [session?.token]);

  function handleLogout() {
    // Capture the id_token BEFORE clearing the stored session: the
    // Keycloak logout needs it as id_token_hint to end the SSO
    // session directly, without its confirmation page.
    const idToken = session?.idToken ?? readSession()?.idToken ?? null;
    try {
      window.localStorage.removeItem(SESSION_KEY);
    } catch {
      // ignore
    }
    resetAntiforgeryToken();
    // Para qualquer query/polling autenticado e descarta o cache da
    // sessão: nada pode chamar a API depois do logout (era o 401
    // repetido ao sair / na home pública).
    void queryClient.cancelQueries();
    queryClient.clear();
    setSession(null);
    setCadastroAd(null);
    setCadastroMode(null);
    setConfirmDelete(null);
    setDescriptionAd(null);
    setPage("inicio");
    // Encerra também a sessão SSO no Keycloak (redireciona para lá).
    void keycloakLogout(idToken);
  }

  function openCadastro(ad: Ad | null) {
    setCadastroAd(ad);
    // A new ad opens on the mode choice (configured field pre-selected
    // there); editing keeps the configured mode, as before.
    setCadastroMode(ad ? startField : null);
    setPage("cadastro");
  }

  // Every ad mutation refreshes the ads list AND the searched
  // republication count together: moving an ad into Publicado (or
  // out of it), deleting or saving one can all move that count.
  const invalidate = () => {
    queryClient.invalidateQueries({ queryKey: ["ads"] });
    queryClient.invalidateQueries({ queryKey: ["republish-count"] });
  };

  const stageMutation = useMutation({
    mutationFn: async (args: { id: number; stage: Stage }) =>
      await api.setAdStage(args),
    onSuccess: invalidate,
    onError: () => {},
  });

  const deleteMutation = useMutation({
    mutationFn: async (id: number) => await api.deleteAd({ id }),
    onSuccess: () => {
      setConfirmDelete(null);
      invalidate();
    },
    onError: () => {},
  });

  const seedMutation = useMutation({
    mutationFn: async () =>
      await api.seedExampleAds({ storeId: effectiveStoreId }),
    onSuccess: invalidate,
    onError: () => {},
  });

  // A página atual já vem filtrada e fatiada do servidor — nada de
  // filtrar a lista inteira no front.
  const ads = adsQuery.data?.ads ?? [];
  const counts = adsQuery.data?.counts ?? {};
  const total = adsQuery.data?.total ?? 0;
  const filteredTotal = adsQuery.data?.filtered_total ?? ads.length;
  const visible = ads;
  // The button's number: the count searched on its own
  // (getRepublishCount above) — the page on screen's flags are only
  // the fallback while that search has not answered yet.
  const republishCount =
    outdatedCountQuery.data?.count ??
    ads.filter((ad) => ad.template_outdated).length;
  const pageCount = Math.max(1, Math.ceil(filteredTotal / pageSize));
  const currentPage = Math.min(adsPage, pageCount - 1);

  // Se a lista encolheu (exclusão, filtro) e a página atual passou
  // da última, volta para a última página válida.
  useEffect(() => {
    if (adsQuery.data && adsPage > pageCount - 1) setAdsPage(pageCount - 1);
  }, [adsQuery.data, adsPage, pageCount]);


  // Page change under the system-wide scroll rules (see pagerGoesUp):
  // in the top pager, Próxima, Anterior, page 1 and forward numbers
  // glide to the top of the list — only when the view is not already
  // there; the bottom pager changes the page in place, except its
  // numbered "1", which glides up like the top pager's. An in-place
  // change does not merely refrain from scrolling: it HOLDS the
  // view (see holdScrollPosition) so the browser cannot move it
  // either — no jump up, no flash of the top, on desktop or mobile.
  // Clicking the current page's number does nothing.
  function goToCardsPage(
    target: number,
    via: PagerVia,
    from: "top" | "bottom",
    pagerEl: HTMLElement | null,
  ) {
    const next = Math.max(0, Math.min(pageCount - 1, target));
    if (next === currentPage) return;
    if (pagerGoesUp(from, via, next, currentPage)) {
      setAdsPage(next);
      scrollToListTop(cardsTopRef.current, 8);
    } else {
      holdPagerInPlace(pagerEl, cardsTopRef.current);
      setAdsPage(next);
    }
  }

  // Boot loading: on a reload the app shows a loading screen and
  // waits until the opening data has arrived — the stores and the
  // settings always, and for a logged-in user also his store's ads,
  // banner, releases and the environment config — and only then
  // reveals the screen, through the page-enter transition. A
  // minimum showing time keeps the spinner from flashing, and a
  // failsafe caps the wait so a slow answer never traps the user
  // on the loading screen.
  // Logged-out there is no boot screen at all: without a session (and
  // no Keycloak callback in flight) the public home renders at once,
  // with no "Aguarde..." — the skeleton only ever appears when there
  // IS a session and the logged-in panel is loading.
  const bootPending =
    storesQuery.isPending ||
    settingsQuery.isPending ||
    (!!session &&
      session.role === "comum" &&
      !storeId &&
      !!storesQuery.data &&
      myStores.length === 1) ||
    (!!storeId &&
      (adsQuery.isPending ||
        bannerQuery.isPending ||
        permissionsQuery.isPending));
  const [booted, setBooted] = useState(
    () => !readSession() && !hasKeycloakCallback(),
  );
  const bootStartRef = useRef(Date.now());
  useEffect(() => {
    if (booted || bootPending) return;
    const wait = Math.max(0, 650 - (Date.now() - bootStartRef.current));
    const timer = window.setTimeout(() => setBooted(true), wait);
    return () => window.clearTimeout(timer);
  }, [booted, bootPending]);
  useEffect(() => {
    const timer = window.setTimeout(() => setBooted(true), 5000);
    return () => window.clearTimeout(timer);
  }, []);

  // Boot loading: while the opening data is still arriving (see
  // bootPending above) the app shows the loading treatment — the
  // skeleton of the screen taking shape below (search bar, pagers
  // and card boxes at their real sizes, so nothing collapses or
  // jumps when the data lands) with the "Aguarde" popup in front —
  // and reveals the real screen, with its enter transition, once
  // everything has loaded. This branch only ever runs with a session
  // (or a Keycloak callback in flight): logged-out, booted starts
  // true and the public home renders at once.
  if (!booted) {
    return (
      <div className="boot-screen min-h-screen bg-[var(--bg)] text-[var(--text)]">
        <div className="mx-auto w-full max-w-5xl px-4 pt-6 pb-10">
          <SkeletonBlock className="h-12 w-56 max-w-full rounded-[var(--radius)]" />
          <SkeletonBlock className="mt-4 h-10 w-full rounded-full" />
          <div className="mt-4">
            <PagerPlaceholder />
          </div>
          <div className="mt-3">
            <SkeletonCards count={6} />
          </div>
          <div className="mt-4">
            <PagerPlaceholder />
          </div>
        </div>
        <AguardePopup />
      </div>
    );
  }

  // Public initial page — presents the MVP, no admin data. The system
  // entry goes straight to Keycloak SSO. The home wears the same
  // identity as the login and the panel, in the theme the visitor
  // picked with the sun/moon toggle (dark by default).
  if (page === "assinar" && !session) {
    return (
      <div
        key={pageAnim.key}
        className={`min-h-screen bg-[var(--bg)] text-[var(--text)] ${pageAnimClass}`}
      >
        <SignupPage
          initialPlan={signupPlan}
          appearance={appearance}
          onToggleAppearance={toggleAppearance}
          onBack={() => setPage("inicio")}
          onEnterSystem={handleEnterSystem}
        />
      </div>
    );
  }

  if (page === "inicio") {
    return (
      <div
        key={pageAnim.key}
        className={`min-h-screen bg-[var(--bg)] text-[var(--text)] ${pageAnimClass}`}
      >
        <LandingPage
          banner={banner}
          appearance={appearance}
          onToggleAppearance={toggleAppearance}
          onAdminClick={handleEnterSystem}
          onSubscribe={(plan) => {
            setSignupPlan(plan);
            setPage("assinar");
            window.scrollTo({ top: 0 });
          }}
        />
      </div>
    );
  }

  // The platform admin's home is the Lojas administration: he manages
  // the stores' people and releases without entering any store — no
  // ads, no panels from the inside.
  if (isAdmin) {
    return (
      <div
        key={pageAnim.key}
        className={`min-h-screen bg-[var(--bg)] text-[var(--text)] ${pageAnimClass}`}
      >
        <AdminStoresPage
          stores={stores}
          currentUsername={session?.username ?? ""}
          onLogout={handleLogout}
        />
      </div>
    );
  }

  // A common user belongs to exactly ONE store (usernames are unique
  // across the tool), so there is no store to pick: while his store is
  // still being resolved he sees a brief entering screen, and if his
  // username is not registered in any store, a notice — never a chooser.
  if (session && !storeId) {
    return (
      <div
        key={pageAnim.key}
        className={`min-h-screen bg-[var(--bg)] text-[var(--text)] ${pageAnimClass}`}
      >
        <div className="bg-[var(--header-bg)] text-[var(--header-text)]">
          <div className="mx-auto w-full max-w-5xl px-4 pt-safe pb-5">
            <div className="mt-4 flex items-center gap-3">
              <div className="min-w-0 flex-1">
                <h1 className="truncate text-lg leading-tight font-extrabold">
                  {storesQuery.isPending
                    ? "Entrando na sua conta…"
                    : "Usuário sem conta"}
                </h1>
                <p className="truncate text-xs opacity-70">
                  Logado como {session.username}
                </p>
              </div>
              <button
                type="button"
                onClick={handleLogout}
                aria-label="Sair da área logada"
                className="flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--header-border)] px-3 py-2 text-sm font-bold"
              >
                <LogOut size={16} aria-hidden />
                Sair
              </button>
            </div>
          </div>
        </div>
        <main className="mx-auto w-full max-w-5xl px-4 pt-10 pb-10">
          {storesQuery.isPending ? (
            <p className="text-center text-sm text-[var(--dim)]">
              Carregando a sua conta…
            </p>
          ) : (
            <div className="mx-auto max-w-md text-center">
              <p className="flex items-center justify-center gap-2 text-lg font-extrabold">
                <Lock size={19} aria-hidden />
                Seu usuário não está cadastrado em nenhuma conta
              </p>
              <p className="mt-2 text-sm leading-relaxed text-[var(--dim)]">
                O usuário <strong className="text-[var(--text)]">{session.username}</strong>{" "}
                não aparece em nenhuma conta da ferramenta. Quem cadastra
                usuários é o administrador da ferramenta ou o super
                usuário de controle da conta — procure um deles para ser
                cadastrado.
              </p>
            </div>
          )}
        </main>
      </div>
    );
  }

  // An inactive store (the platform admin inactivated it, e.g. for
  // non-payment) blocks everyone from entering it until reactivated.
  if (session && storeId && currentStore && !currentStore.active) {
    return (
      <div
        key={pageAnim.key}
        className={`min-h-screen bg-[var(--bg)] text-[var(--text)] ${pageAnimClass}`}
      >
        <div className="bg-[var(--header-bg)] text-[var(--header-text)]">
          <div className="mx-auto w-full max-w-5xl px-4 pt-safe pb-5">
            <div className="mt-4 flex items-center gap-3">
              <div className="min-w-0 flex-1">
                <h1 className="truncate text-lg leading-tight font-extrabold">
                  Conta inativada
                </h1>
                <p className="truncate text-xs opacity-70">
                  {currentStore.name}
                </p>
              </div>
              <button
                type="button"
                onClick={handleLogout}
                aria-label="Sair da área logada"
                className="flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--header-border)] px-3 py-2 text-sm font-bold"
              >
                <LogOut size={16} aria-hidden />
                Sair
              </button>
            </div>
          </div>
        </div>
        <main className="mx-auto w-full max-w-5xl px-4 pt-10 pb-10">
          <div className="mx-auto max-w-md text-center">
            <p className="flex items-center justify-center gap-2 text-lg font-extrabold">
              <Lock size={19} aria-hidden />
              Esta conta está inativada
            </p>
            <p className="mt-2 text-sm leading-relaxed text-[var(--dim)]">
              O administrador da ferramenta inativou a conta{" "}
              <strong className="text-[var(--text)]">
                {currentStore.name}
              </strong>
              {currentStore.inactive_reason
                ? ` — ${currentStore.inactive_reason}`
                : ""}
              . Enquanto ela estiver inativada, ninguém entra nas
              publicações dela. Procure o administrador da ferramenta para
              regularizar.
            </p>
          </div>
        </main>
      </div>
    );
  }

  // Admin area — only reachable with an active session (guard above).
  // Painel, Cadastro and Configurações all live behind the login, and every
  // admin top bar carries the Sair (logoff) button.
  if (page === "cadastro") {
    // A new ad first asks how the part enters (fotos / código de
    // barras / SKU / busca no catálogo), with the configured initial
    // field pre-selected; the chosen mode then drives the whole flow:
    // Fotos runs the full 6-step flow with photo analysis; SKU /
    // código de barras run the short consultation flow, where the
    // photo only fills the ad; catálogo runs the same short flow but
    // opens straight on the Mercado Livre catalog sheet search
    // (buy box).
    const cadastroFlowMode = cadastroMode ?? startField;
    return (
      <div
        key={pageAnim.key}
        className={`min-h-screen bg-[var(--bg)] text-[var(--text)] ${pageAnimClass}`}
      >
        {!cadastroAd && cadastroMode === null ? (
          <CadastroModePicker
            storeId={effectiveStoreId}
            defaultMode={startField}
            plan={currentPlan}
            canUseAiPhoto={canUseAiPhoto}
            canUseBarcode={canUseBarcode}
            canUseCatalogDispute={canUseCatalogDispute}
            onChoose={setCadastroMode}
            onBack={() => setPage("painel")}
            onLogout={handleLogout}
          />
        ) : cadastroFlowMode === "fotos" ? (
          <CadastroPage
            key={cadastroAd?.id ?? "novo"}
            ad={cadastroAd}
            storeId={effectiveStoreId}
            photoLimit={photoLimit}
            aiThreshold={aiThreshold}
            catalogPageSize={catalogPageSize}
            startField={cadastroFlowMode}
            adTemplate={adTemplate}
            canPublish={canPublish}
            onBack={() => setPage("painel")}
            onLogout={handleLogout}
            onSaved={() => {
              invalidate();
              setPage("painel");
            }}
          />
        ) : (
          <CadastroRapidoPage
            key={`${cadastroFlowMode}-${cadastroAd?.id ?? "novo"}`}
            ad={cadastroAd}
            storeId={effectiveStoreId}
            mode={cadastroFlowMode}
            catalogPageSize={catalogPageSize}
            adTemplate={adTemplate}
            canPublish={canPublish}
            onBack={() => setPage("painel")}
            onLogout={handleLogout}
            onSaved={() => {
              invalidate();
              setPage("painel");
            }}
          />
        )}
      </div>
    );
  }

  if (page === "configuracoes") {
    return (
      <div
        key={pageAnim.key}
        className={`min-h-screen bg-[var(--bg)] text-[var(--text)] ${pageAnimClass}`}
      >
        <SettingsPage
          banner={banner}
          storeId={effectiveStoreId}
          startField={startField}
          adTemplate={adTemplate}
          pagination={paginationConfig}
          photoLimit={photoLimit}
          photoLimitMax={photoLimitMax}
          aiThreshold={aiThreshold}
          session={session}
          userPermissions={userPermissions}
          userLimit={userLimit}
          totalUsers={totalUsers}
          canEditIdentity={canEditIdentity}
          canEditBanner={canEditBanner}
          plan={currentPlan}
          isStoreManager={isStoreManager}
          managerUsername={currentStore?.manager_username ?? ""}
          onBack={() => setPage("painel")}
          onLogout={handleLogout}
        />
      </div>
    );
  }

  if (page === "precos" && canValidatePrice) {
    return (
      <div
        key={pageAnim.key}
        className={`min-h-screen bg-[var(--bg)] text-[var(--text)] ${pageAnimClass}`}
      >
        <PriceAnalysisPage
          storeId={effectiveStoreId}
          canChangePrice={canChangePrice}
          pageSize={pricePageSize}
          onBack={() => setPage("painel")}
          onLogout={handleLogout}
        />
      </div>
    );
  }

  if (page === "perguntas" && canSeeQuestions) {
    return (
      <div
        key={pageAnim.key}
        className={`min-h-screen bg-[var(--bg)] text-[var(--text)] ${pageAnimClass}`}
      >
        <QuestionsPage
          storeId={effectiveStoreId}
          canAnswer={canAnswerQuestions}
          canUseSuggestion={canUseAnswerSuggestion}
          plan={currentPlan}
          onBack={() => setPage("painel")}
          onLogout={handleLogout}
        />
      </div>
    );
  }

  if (page === "republicar" && canRepublish) {
    return (
      <div
        key={pageAnim.key}
        className={`min-h-screen bg-[var(--bg)] text-[var(--text)] ${pageAnimClass}`}
      >
        <RepublishPage
          storeId={effectiveStoreId}
          pageSize={republishPageSize}
          adTemplate={adTemplate}
          onBack={() => setPage("painel")}
          onLogout={handleLogout}
        />
      </div>
    );
  }

  if (page === "relatorios" && canViewReports) {
    return (
      <div
        key={pageAnim.key}
        className={`min-h-screen bg-[var(--bg)] text-[var(--text)] ${pageAnimClass}`}
      >
        <ReportsPage
          key={salesFeePercent}
          storeId={effectiveStoreId}
          ads={reportsAdsQuery.data?.ads ?? []}
          salesFeePercent={salesFeePercent}
          canEditMargin={canEditMargin}
          pageSize={reportPageSize}
          onBack={() => setPage("painel")}
          onLogout={handleLogout}
        />
      </div>
    );
  }

  return (
    <div
        key={pageAnim.key}
        className={`min-h-screen bg-[var(--bg)] text-[var(--text)] ${pageAnimClass}`}
      >
      {/* Brand header — part of the normal page flow on purpose: it scrolls
          away with the content instead of staying fixed over the list. */}
      <header className="bg-[var(--header-bg)] text-[var(--header-text)]">
        <div className="mx-auto w-full max-w-5xl px-4 pt-safe pb-5">
          {/* Product brand, same as the public home's header: the logged-in
              panel is the same product, not a different skin. */}
          <div className="mt-4 flex items-center gap-3">
            <FarolAnimated
              size={40}
              decorative
              className="h-10 w-10 rounded-[var(--radius)]"
            />
            <div>
              <p className="text-base leading-tight font-extrabold tracking-tight uppercase">
                FarolML
              </p>
              <p className="text-xs opacity-70">
                Preço certo, buy box sob controle · Mercado Livre
              </p>
            </div>
            <div className="ml-auto">
              <ThemeToggle
                appearance={appearance}
                onToggle={toggleAppearance}
              />
            </div>
          </div>
          {/* Store banner — small on purpose so it never covers the list.
              The default logo is the app's own emblem (black shield, white
              car, red gear), always rendered in the fixed 48 × 48 px slot
              beside the store name; the whole banner is swappable from the
              Configurações page (name, tagline and logo, including
              uploading your own logo); its color follows the sun/moon
              theme, there is no per-store banner color. It scrolls away with the page like
              everything else. */}
          <div
            className={`mt-3 flex items-center gap-3 rounded-xl border px-3 py-2.5 ${BANNER_BAR_CLASS}`}
          >
            {bannerLogo ? (
              <img
                src={bannerLogo}
                alt={`Logo de ${banner.store_name}`}
                width={LOGO_SIZE_PX}
                height={LOGO_SIZE_PX}
                className={LOGO_CLASS}
              />
            ) : null}
            <div className="min-w-0 flex-1">
              <p className="text-[13px] leading-tight font-extrabold tracking-tight uppercase min-[480px]:text-[15px] [display:-webkit-box] [-webkit-box-orient:vertical] [-webkit-line-clamp:2] overflow-hidden">
                {banner.store_name}
              </p>
              <p className="mt-0.5 truncate text-xs opacity-70">
                {banner.tagline}
              </p>
            </div>
            {(
              <div className="shrink-0 text-right">
                <p className="text-xl leading-none font-extrabold">{total}</p>
                <p className="mt-0.5 text-xs tracking-wide uppercase opacity-60">
                  anúncios
                </p>
              </div>
            )}
          </div>

          {/* Funnel summary — one aligned cell per stage, counts in a row. */}
          {(
          <ol
            className="mt-5 grid grid-cols-3 gap-x-3 gap-y-3 sm:grid-cols-6"
            aria-label="Funil de anúncios"
          >
            {STAGES.map((stage, i) => (
              <li key={stage.key} className="min-w-0">
                <p className="truncate text-xs tracking-wide uppercase opacity-60">
                  {i + 1}. {stage.label}
                </p>
                <p className="mt-0.5 text-2xl leading-none font-extrabold text-[var(--accent-strong)]">
                  {counts[stage.key] ?? 0}
                </p>
              </li>
            ))}
          </ol>
          )}

          <div className="mt-5 flex flex-col gap-2 sm:flex-row">
            {canCreate ? (
              <button
                type="button"
                onClick={() => openCadastro(null)}
                className="flex w-full items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-3 text-base font-bold text-[var(--accent-ink)] sm:w-auto sm:flex-1"
              >
                <Plus size={20} strokeWidth={2.5} aria-hidden />
                Novo anúncio
              </button>
            ) : null}
            {!canValidatePrice && currentPlan === "basic" ? (
              <div className="w-full sm:w-auto sm:flex-1">
                <LockedPlanCard
                  compact
                  title="Análise de preços e disputa de buy box"
                  text="Acompanhe a disputa de catálogo e o preço para ganhar."
                  plan={currentPlan}
                  requiredPlan="medium"
                />
              </div>
            ) : null}
            {canValidatePrice ? (
              <button
                type="button"
                onClick={() => setPage("precos")}
                className="flex w-full items-center justify-center gap-2 rounded-[var(--radius)] border border-[var(--header-border)] px-4 py-3 text-base font-bold sm:w-auto"
              >
                <TrendingUp size={19} aria-hidden />
                Análise de preços
              </button>
            ) : null}
            {canSeeQuestions ? (
              <button
                type="button"
                onClick={() => setPage("perguntas")}
                className="flex w-full items-center justify-center gap-2 rounded-[var(--radius)] border border-[var(--header-border)] px-4 py-3 text-base font-bold sm:w-auto"
              >
                <MessageCircleQuestion size={19} aria-hidden />
                Perguntas
                {pendingQuestions > 0 ? (
                  <span className="rounded-full bg-[var(--warning-soft)] px-2 py-0.5 text-xs font-extrabold text-[var(--warning)]">
                    {pendingQuestions}
                  </span>
                ) : null}
              </button>
            ) : null}
            {canViewReports ? (
              <button
                type="button"
                onClick={() => setPage("relatorios")}
                className="flex w-full items-center justify-center gap-2 rounded-[var(--radius)] border border-[var(--header-border)] px-4 py-3 text-base font-bold sm:w-auto"
              >
                <ListChecks size={19} aria-hidden />
                Relatórios
              </button>
            ) : null}
            {canRepublish && republishCount > 0 ? (
              <button
                type="button"
                onClick={() => setPage("republicar")}
                className="flex w-full items-center justify-center gap-2 rounded-[var(--radius)] border border-[var(--warning-border)]/60 bg-[var(--warning-soft)]/15 px-4 py-3 text-base font-bold sm:w-auto"
              >
                <RefreshCw size={19} aria-hidden />
                Republicar identidade
                <span className="rounded-full bg-[var(--warning-soft)] px-2 py-0.5 text-xs font-extrabold text-[var(--warning)]">
                  {republishCount}
                </span>
              </button>
            ) : null}
            <button
              type="button"
              onClick={() => setPage("configuracoes")}
              className="flex w-full items-center justify-center gap-2 rounded-[var(--radius)] border border-[var(--header-border)] px-4 py-3 text-base font-bold sm:w-auto"
            >
              <Settings size={19} aria-hidden />
              Configurações
            </button>
            <button
              type="button"
              onClick={handleLogout}
              aria-label="Sair da área do admin"
              className="flex w-full items-center justify-center gap-2 rounded-[var(--radius)] border border-[var(--header-border)] px-4 py-3 text-base font-bold sm:w-auto"
            >
              <LogOut size={19} aria-hidden />
              Sair
            </button>
          </div>

          {session ? (
            <p className="mt-3 text-xs opacity-70">
              Logado como <strong>{session.username}</strong> ·{" "}
              {isAdmin ? "administrador — pode tudo" : "usuário comum"}
              {!isAdmin && currentStore ? (
                <>
                  {" "}
                  · super usuário de controle desta conta:{" "}
                  <strong>{currentStore.manager_username}</strong>
                </>
              ) : null}
              {!isAdmin && myPermissions
                ? ` — pode: ${[
                    myPermissions.create_ads ? "cadastrar" : null,
                    myPermissions.publish_ads ? "publicar" : null,
                    myPermissions.change_price ? "mudar preços" : null,
                    myPermissions.edit_identity ? "identidade visual" : null,
                    myPermissions.edit_banner ? "banner" : null,
                    myPermissions.edit_margin ? "margem dos relatórios" : null,
                    myPermissions.edit_photo_limit
                      ? "quantidade de fotos"
                      : null,
                    myPermissions.edit_ai_threshold
                      ? "índice da IA"
                      : null,
                    myPermissions.validate_price ? "validar preços" : null,
                    myPermissions.view_reports ? "relatórios" : null,
                  ]
                    .filter(Boolean)
                    .join(", ") || "nada por enquanto"}`
                : ""}
            </p>
          ) : null}
          {session && isStoreManager ? (
            <p className="mt-2 flex items-start gap-1.5 text-xs font-semibold text-[var(--accent-strong)]">
              <ShieldCheck size={14} aria-hidden className="mt-px shrink-0" />
              <span>
                Você é o administrador desta conta (super usuário de
                controle) — é você quem faz as liberações aqui.
              </span>
            </p>
          ) : null}
          {session &&
          currentStore &&
          currentStore.manager_username === session.username &&
          currentStore.manager_disabled ? (
            <p className="mt-2 flex items-start gap-1.5 text-xs font-semibold text-[var(--danger)]">
              <AlertTriangle size={14} aria-hidden className="mt-px shrink-0" />
              <span>
                Seu super usuário está desativado pelo administrador da
                ferramenta — por enquanto você não faz liberações nesta
                conta.
              </span>
            </p>
          ) : null}
        </div>
      </header>

      {/* Search + filters — part of the normal page flow: the whole page is
          one single scroll, nothing stays pinned on screen. This block
          is also the landing anchor of a forward page change: the
          scroll stops here, with the busca in view, not at the very
          top of the screen. */}
      {(
      <div ref={cardsTopRef} className="scroll-mt-2 border-b border-[var(--border)]">
        <div className="mx-auto w-full max-w-5xl px-4">
          <div className="flex flex-col gap-2 py-3">
            <label className="relative block">
              <Search
                size={18}
                aria-hidden
                className="pointer-events-none absolute top-1/2 left-3 -translate-y-1/2 text-[var(--dim)]"
              />
              <input
                type="search"
                aria-label="Buscar anúncio"
                placeholder="Buscar por título, SKU, código de barras ou ML…"
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                className="w-full rounded-full border border-[var(--border)] bg-[var(--surface)] py-2 pr-3 pl-9 text-sm"
              />
            </label>
            <div className="flex items-start justify-between gap-2">
              {/* The 2 filters share ONE line, on mobile and on
                  desktop alike: the stage filter aligned to the
                  LEFT, the organizer to the RIGHT, each combo sized
                  to its own text (the caption on its own line above
                  the select — see ComboSelect). The stage filter is
                  the standardized combo box too — the counts ride
                  inside the options, like any e-commerce filter. */}
              <ComboSelect
                caption="Filtrar por etapa"
                captionIcon={<ListFilter size={13} aria-hidden />}
                ariaLabel="Filtrar os anúncios por etapa"
                value={filter}
                onChange={(v) => setFilter(v as Stage | "todos")}
                options={[
                  { value: "todos", label: `Todos (${total})` },
                  ...STAGES.map((stage) => ({
                    value: stage.key,
                    label: `${stage.label} (${counts[stage.key] ?? 0})`,
                  })),
                ]}
              />
              {/* The organizer, like every list in the system: the
                  e-commerce "Ordenar por" dropdown. */}
              <SortSelect
                value={cardsSort}
                onChange={setCardsSort}
                ariaLabel="Ordenar os anúncios"
              />
            </div>
          </div>
        </div>
      </div>
      )}

      <main className="mx-auto w-full max-w-5xl px-4 pt-4 pb-10">
        {session ? (
          <CredentialApprovalCard username={session.username} />
        ) : null}
        {/* Sem bloco separado de "publicações recentes": a lista de
            cards abaixo É a lista de publicações da conta. */}
        {adsQuery.isPending ? (
          <>
            <div className="mb-3">
              <PagerPlaceholder />
            </div>
            <SkeletonCards count={pageSize} />
            <div className="mt-4">
              <PagerPlaceholder />
            </div>
            <AguardePopup />
          </>
        ) : adsQuery.error ? (
          <div className="py-16 text-center">
            <p className="text-[var(--dim)]">
              Não foi possível carregar os anúncios.
            </p>
            <button
              type="button"
              onClick={() => adsQuery.refetch()}
              className="mt-3 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-4 py-2 font-semibold"
            >
              Tentar de novo
            </button>
          </div>
        ) : total === 0 ? (
          <div className="py-14 text-center">
            <p className="text-lg font-bold">Nenhum anúncio por aqui ainda</p>
            <p className="mx-auto mt-2 max-w-sm text-sm text-[var(--dim)]">
              Comece do zero com o botão Novo anúncio, ou carregue os anúncios
              de exemplo com fotos para ver o painel funcionando.
            </p>
            <div className="mt-5 flex flex-col items-center gap-2 sm:flex-row sm:justify-center">
              <button
                type="button"
                onClick={() => seedMutation.mutate()}
                disabled={seedMutation.isPending}
                className="rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 font-bold text-[var(--accent-ink)] disabled:opacity-60"
              >
                {seedMutation.isPending
                  ? "Carregando…"
                  : "Carregar anúncios de exemplo"}
              </button>
              {canCreate ? (
                <button
                  type="button"
                  onClick={() => openCadastro(null)}
                  className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-4 py-2.5 font-semibold"
                >
                  Criar o primeiro anúncio
                </button>
              ) : null}
            </div>
            {seedMutation.error ? (
              <p className="mt-3 text-sm text-[var(--danger)]">
                Não foi possível carregar os exemplos. Tente de novo.
              </p>
            ) : null}
          </div>
        ) : visible.length === 0 ? (
          <p className="py-16 text-center text-[var(--dim)]">
            Nenhum anúncio nesta etapa com esse filtro.
          </p>
        ) : (
          <>
            <div>
              <ListPager
                page={currentPage}
                pages={pageCount}
                total={filteredTotal}
                perPage={pageSize}
                itemLabel={
                  filteredTotal === 1
                    ? "anúncio neste filtro"
                    : "anúncios neste filtro"
                }
                ariaLabel="Paginação dos anúncios"
                onGoTo={(pg, via, el) => goToCardsPage(pg, via, "top", el)}
              />
            </div>
            {/* No key on the list itself: a page change swaps the
                CARDS (each keyed by its ad) inside the same list —
                the container never unmounts, so its height never
                collapses mid-change for the browser to clamp the
                scroll against (one of the ways the view used to
                flash the top on desktop). The cards' enter
                animation still plays: each new page's cards are
                new elements. */}
            <ul className="no-scroll-anchor mt-3 grid grid-cols-1 gap-3 sm:grid-cols-2">
              {visible.map((ad, idx) => (
                <AdCard
                  key={ad.id}
                  ad={ad}
                  canManage={canPublish}
                  canDelete={isAdmin}
                  templateOutdated={ad.template_outdated}
                  enterDelayMs={idx * 70}
                  onAdvance={(stage) =>
                    stageMutation.mutate({ id: ad.id, stage })
                  }
                  onEdit={() => openCadastro(ad)}
                  onDelete={() =>
                    openPopupAtTop(() => setConfirmDelete(ad))
                  }
                  // The description popup is the exception to the
                  // popups-open-at-the-top rule: it opens right where
                  // it is, over the card the user tapped.
                  onViewDescription={() => setDescriptionAd(ad)}
                  onRepublish={
                    canRepublish && ad.template_outdated
                      ? () => setPage("republicar")
                      : undefined
                  }
                />
              ))}
            </ul>
            <div className="mt-4">
              <ListPager
                page={currentPage}
                pages={pageCount}
                total={filteredTotal}
                perPage={pageSize}
                itemLabel={
                  filteredTotal === 1
                    ? "anúncio neste filtro"
                    : "anúncios neste filtro"
                }
                ariaLabel="Paginação dos anúncios"
                onGoTo={(pg, via, el) => goToCardsPage(pg, via, "bottom", el)}
              />
            </div>
          </>
        )}

      </main>

      {storeId ? (
        <ScreenTutorial storeId={storeId} tutorial="painel" />
      ) : null}

      {confirmDelete !== null ? (
        <BodyPortal>
        <div
          className="fixed inset-0 z-50 flex items-end justify-center bg-black/50 p-4 sm:items-center"
          role="dialog"
          aria-modal="true"
          aria-label="Excluir anúncio"
          onClick={(event) => {
            // A tap/click on the dimmed backdrop (outside the panel) closes.
            if (event.target === event.currentTarget) setConfirmDelete(null);
          }}
        >
          <div className="w-full max-w-sm rounded-[var(--radius)] bg-[var(--surface)] p-5">
            <p className="font-bold">Excluir este anúncio?</p>
            <p className="mt-1.5 text-sm text-[var(--dim)]">
              “{confirmDelete.title}” sai do painel e não dá para desfazer.
            </p>
            {deleteMutation.error ? (
              <p className="mt-2 text-sm text-[var(--danger)]">
                Não foi possível excluir. Tente de novo.
              </p>
            ) : null}
            <div className="mt-4 flex gap-2">
              <button
                type="button"
                onClick={() => setConfirmDelete(null)}
                className="flex-1 rounded-[var(--radius)] border border-[var(--border)] px-4 py-2.5 font-semibold"
              >
                Cancelar
              </button>
              <button
                type="button"
                onClick={() => deleteMutation.mutate(confirmDelete.id)}
                disabled={deleteMutation.isPending}
                className="flex-1 rounded-[var(--radius)] bg-[var(--danger)] px-4 py-2.5 font-bold text-white disabled:opacity-60"
              >
                {deleteMutation.isPending ? "Excluindo…" : "Excluir"}
              </button>
            </div>
          </div>
        </div>
        </BodyPortal>
      ) : null}

      {descriptionAd !== null ? (
        <BodyPortal>
        <div
          className="fixed inset-0 z-50 flex items-start justify-center bg-black/50 p-2 pt-[max(0.5rem,env(safe-area-inset-top))] pb-[max(0.5rem,env(safe-area-inset-bottom))] sm:items-center sm:p-4"
          role="dialog"
          aria-modal="true"
          aria-label={`Descrição do anúncio ${descriptionAd.title}`}
          onClick={(event) => {
            // A tap/click on the dimmed backdrop (outside the panel) closes.
            if (event.target === event.currentTarget) setDescriptionAd(null);
          }}
        >
          {/* Same place as the price-correction overlay: on the phone
              the panel sits at the TOP of the overlay and takes almost
              the whole viewport height, so the rendered-HTML preview
              inside gets as much room as possible. The one difference
              from the prices overlay: opening this one does NOT glide
              the page up — it opens right where the user is, over the
              tapped card (it renders through BodyPortal on the current
              view). On larger screens it is centred, about 80% of the
              viewport wide (capped at max-w-4xl). */}
          <div className="flex max-h-[calc(100dvh-1rem)] w-full min-w-0 max-w-lg flex-col overflow-hidden rounded-[var(--radius)] bg-[var(--surface)] p-4 shadow-2xl sm:max-h-[92dvh] sm:p-5 sm:w-[80vw] sm:max-w-4xl">
            <div className="flex items-start justify-between gap-3">
              <div className="min-w-0">
                <p className="font-bold">Descrição do anúncio</p>
                <p className="mt-0.5 line-clamp-2 text-sm break-words text-[var(--dim)]">
                  {descriptionAd.title}
                </p>
              </div>
              <button
                type="button"
                onClick={() => setDescriptionAd(null)}
                aria-label="Fechar descrição"
                data-tooltip="Fechar descrição"
                className="btn-icon flex h-11 w-11 shrink-0 items-center justify-center rounded-full border border-[var(--border)]"
              >
                <X size={16} aria-hidden />
              </button>
            </div>
            <div className="mt-3 min-h-0 flex-1 overflow-x-hidden overflow-y-auto overscroll-contain pr-0.5">
              <pre className="max-w-full overflow-x-hidden rounded-lg bg-[var(--bg)] px-3 py-2.5 font-sans text-sm break-words whitespace-pre-wrap [overflow-wrap:anywhere]">
                {adStoredDescription(descriptionAd)}
              </pre>
              {adTemplate.enabled ? (
                <div className="mt-4 min-w-0 max-w-full">
                  <p className="flex items-start gap-1.5 text-xs font-bold tracking-wide text-[var(--dim)] uppercase">
                    <FileCode2 size={14} aria-hidden />
                    Como fica no HTML da identidade visual
                  </p>
                  <div className="mt-1.5 min-w-0 max-w-full">
                    <AdHtmlPreview
                      startOpen
                      tall
                      html={buildAdHtml(
                        adTemplate,
                        adStoredDescription(descriptionAd),
                      )}
                    />
                  </div>
                  {!descriptionAd.template_outdated ? (
                    <p className="mt-2 text-xs leading-relaxed text-[var(--dim)]">
                      Esta prévia é montada com o HTML atual das
                      Configurações — mexeu nele, já aparece aqui. Se o modelo
                      mudou depois que este anúncio foi publicado, a versão
                      publicada no Mercado Livre continua a anterior, diferente
                      desta: salvar o HTML aqui não altera a publicação.
                    </p>
                  ) : null}
                </div>
              ) : (
                <p className="mt-3 text-xs leading-relaxed text-[var(--dim)]">
                  A identidade visual em HTML está desligada nas
                  Configurações (uso avançado) — este anúncio vai só com a
                  descrição acima, sem o HTML.
                </p>
              )}
              {descriptionAd.template_outdated ? (
                <p className="mt-2 flex items-start gap-2 rounded-lg bg-[var(--warning-soft)] px-3 py-2.5 text-xs leading-relaxed text-[var(--warning)] ">
                  <AlertTriangle
                    size={14}
                    aria-hidden
                    className="mt-0.5 shrink-0"
                  />
                  <span>
                    <strong>
                      A identidade visual mudou depois que este anúncio
                      foi publicado.
                    </strong>{" "}
                    A publicação no Mercado Livre está com a versão{" "}
                    {descriptionAd.template_version ?? 1} do HTML, com o
                    preenchimento{" "}
                    {(descriptionAd.template_enabled ?? true)
                      ? "ligado"
                      : "desligado"}
                    , e a identidade atual é a versão {adTemplate.version},
                    com o preenchimento{" "}
                    {adTemplate.enabled ? "ligado" : "desligado"} — são
                    diferentes. Salvar a identidade nas Configurações não
                    altera a publicação.
                  </span>
                </p>
              ) : null}
            </div>
            <button
              type="button"
              onClick={() => setDescriptionAd(null)}
              className="mt-4 min-h-11 w-full shrink-0 rounded-[var(--radius)] border border-[var(--border)] px-10 py-2.5 font-semibold sm:w-auto sm:self-center"
            >
              Fechar
            </button>
          </div>
        </div>
        </BodyPortal>
      ) : null}
    </div>
  );
}
