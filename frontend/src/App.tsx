import { useEffect, useRef, useState } from "react";
import { useMutation, useQuery, useQueryClient, keepPreviousData } from "@tanstack/react-query";
import { AlertTriangle, ChevronDown, FileCode2, ListChecks, ListFilter, Lock, LogOut, Menu, Plus, RefreshCw, Search, MessageCircle, MessageCircleQuestion, Settings, ShieldCheck, TrendingUp, Truck, X } from "lucide-react";
import { api } from "./api/client";
import { WaitPopup, BodyPortal, ComboSelect, ListPager, PagerPlaceholder, STAGES, SkeletonBlock, SkeletonCards, SortSelect, holdPagerInPlace, openPopupAtTop, pagerGoesUp, scrollToListTop, type Ad, type ListSort, type PaginationConfig, type PagerVia, type Stage } from "./components/shared";
import { AdminStoresPage } from "./features/admin/AdminStoresPage";
import { CredentialApprovalCard } from "./features/admin/CredentialApprovalCard";
import { AdCard } from "./features/ads/AdCard";
import { AdHtmlPreview } from "./features/ads/AdHtmlPreview";
import { adStoredDescription } from "./features/ads/ad-helpers";
import { RegistrationModePicker, type RegistrationMode } from "./features/registration/RegistrationModePicker";
import { RegistrationPage } from "./features/registration/RegistrationPage";
import { QuickRegistrationPage } from "./features/registration/QuickRegistrationPage";
import { SettingsPage } from "./features/settings/SettingsPage";
import { LandingPage } from "./features/home/LandingPage";
import { SignupPage } from "./features/plans/SignupPage";
import { LockedPlanCard } from "./features/plans/LockedPlanCard";
import type { PlanId } from "./features/plans/plans";
import { ThemeToggle, useAppearance } from "./components/ThemeToggle";
import { FarolAnimated } from "./components/FarolAnimated";
import { preloadSessionImage } from "./features/integration/IntegrationPage";
import { MercadoLivreLinkGatePage } from "./features/integration/MercadoLivreLinkGatePage";
import { ScreenTutorial } from "./features/tutorial/ScreenTutorial";
import { PriceAnalysisPage } from "./features/prices/PriceAnalysisPage";
import { QuestionsPage } from "./features/questions/QuestionsPage";
import { PostSalePage } from "./features/post-sale/PostSalePage";
import { RepublishPage } from "./features/republish/RepublishPage";
import { ReportsPage, type ReportKind } from "./features/reports/ReportsPage";
import {
  logout as keycloakLogout,
  startKeycloakLogin,
} from "./lib/keycloak";
import { clearLegacySession, resetAntiforgeryToken, setUnauthorizedHandler } from "./lib/space-sdk/client";
import { DEFAULT_AD_TEMPLATE, DEFAULT_BANNER, LOGO_CLASS, LOGO_SIZE_PX, bannerLogoSrc, BANNER_BAR_CLASS, buildAdHtml, permissionsFor, sessionFromMe, type AdTemplate, type Banner, type Page, type SessionUser, type StartField, type Store, type UserPermissions } from "./lib/app-helpers";

export function App() {
  const queryClient = useQueryClient();
  const [session, setSession] = useState<SessionUser | null>(null);
  const [sessionChecked, setSessionChecked] = useState(false);
  const [page, setPage] = useState<Page>(() =>
    new URLSearchParams(window.location.search).has("payment")
      ? "signup"
      : "home",
  );
  const [filter, setFilter] = useState<Stage | "all">("all");
  const [search, setSearch] = useState("");

  const [registrationAd, setRegistrationAd] = useState<Ad | null>(null);

  const [registrationMode, setRegistrationMode] = useState<RegistrationMode | null>(null);
  const [confirmDelete, setConfirmDelete] = useState<Ad | null>(null);

  const [signupPlan, setSignupPlan] = useState<PlanId>(() => {
    const draft = sessionStorage.getItem("farolml-signup-draft");
    if (draft) {
      try {
        const plan = (JSON.parse(draft) as { plan?: string }).plan;
        if (plan === "basic" || plan === "medium" || plan === "complete")
          return plan;
      } catch {
        sessionStorage.removeItem("farolml-signup-draft");
      }
    }
    return "medium";
  });
  const [loginError, setLoginError] = useState(false);

  const [descriptionAd, setDescriptionAd] = useState<Ad | null>(null);
  const [menuOpen, setMenuOpen] = useState(false);
  const [initialReport, setInitialReport] =
    useState<ReportKind>("despachar");
  const [funnelOpen, setFunnelOpen] = useState(false);

  const storeId = session?.storeId ?? null;

  const effectiveStoreId = storeId ?? "01a28b99-2802-7002-8000-000000000002";
  const isAdmin = session?.role === "admin";
  const mlConnectionQuery = useQuery({
    queryKey: ["ml-connection", storeId],
    queryFn: () => api.getMlConnection({ storeId: effectiveStoreId }),
    enabled: !!session && !!storeId && !isAdmin,
    refetchInterval: (query) =>
      query.state.data && !query.state.data.link_gate_passed
        ? 5000
        : false,
  });
  const mlGatePassed =
    !session ||
    isAdmin ||
    !storeId ||
    (mlConnectionQuery.data?.link_gate_passed ?? false);

  const storesQuery = useQuery({
    queryKey: ["stores"],
    queryFn: () => api.getStores(),

    enabled: !!session,
  });
  const stores: Store[] = storesQuery.data?.stores ?? [];
  const currentStore: Store | null =
    stores.find((s) => s.id === storeId) ?? null;

  const myStores: Store[] =
    session && session.role === "comum"
      ? stores.filter((s) => s.members.includes(session.username))
      : [];

  const isStoreManager =
    !!session &&
    !!currentStore &&
    currentStore.manager_username === session.username &&
    !currentStore.manager_disabled;

  const bannerQuery = useQuery({
    queryKey: ["banner", storeId],
    queryFn: () => api.getBanner({ storeId: effectiveStoreId }),
    enabled: !!storeId && mlGatePassed,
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

  useEffect(() => {
    preloadSessionImage(banner.custom_logo_url);
  }, [banner.custom_logo_url]);

  useEffect(() => {
    clearLegacySession();
    let cancelled = false;
    const params = new URLSearchParams(window.location.search);
    const returningFromLogin = params.get("login") === "1";
    const failedLogin = params.get("login_error") === "1";
    (async () => {
      try {
        const attempts = returningFromLogin ? 4 : 1;
        for (let attempt = 0; attempt < attempts; attempt++) {
          const status = await api.getSession();
          if (cancelled) return;
          if (status.authenticated && status.user) {
            setSession(sessionFromMe(status.user));
            setPage("dashboard");
            if (returningFromLogin || failedLogin)
              window.history.replaceState(null, "", "/");
            return;
          }
          if (attempt + 1 < attempts)
            await new Promise((resolve) => window.setTimeout(resolve, 700));
        }
        if (returningFromLogin || failedLogin) setLoginError(true);
      } catch {
        if (returningFromLogin || failedLogin) setLoginError(true);
      } finally {
        if (!cancelled) setSessionChecked(true);
      }
    })();
    return () => {
      cancelled = true;
    };
  }, []);

  const settingsQuery = useQuery({

    queryKey: ["settings", storeId],
    queryFn: () => api.getSettings({ storeId: storeId ?? undefined }),
    enabled: !!session && mlGatePassed,
  });
  const startField: StartField =
    settingsQuery.data?.settings.cadastro_start_field ?? "fotos";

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

  const pricePageSize = (
    [5, 10, 15].includes(paginationConfig.price_page_size)
      ? paginationConfig.price_page_size
      : 10
  ) as 5 | 10 | 15;

  const reportPageSize = (
    [10, 20, 50].includes(paginationConfig.report_page_size ?? 10)
      ? (paginationConfig.report_page_size ?? 10)
      : 10
  ) as 10 | 20 | 50;

  const republishPageSize = (
    [10, 20, 50].includes(paginationConfig.republish_page_size ?? 10)
      ? (paginationConfig.republish_page_size ?? 10)
      : 10
  ) as 10 | 20 | 50;

  const catalogPageSize = (
    [5, 10, 15].includes(paginationConfig.catalog_page_size ?? 5)
      ? (paginationConfig.catalog_page_size ?? 5)
      : 5
  ) as 5 | 10 | 15;

  const [adsPage, setAdsPage] = useState(0);

  const [cardsSort, setCardsSort] = useState<ListSort>("recentes");

  const cardsTopRef = useRef<HTMLDivElement | null>(null);

  const [pageAnim, setPageAnim] = useState<{
    key: number;
    dir: "fwd" | "back";
  }>({ key: 0, dir: "fwd" });
  const prevPageRef = useRef(page);
  useEffect(() => {
    if (prevPageRef.current === page) return;
    const back = page === "dashboard" || page === "home";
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
        ...(filter !== "all" ? { stage: filter } : {}),
        ...(search.trim() ? { search: search.trim() } : {}),
        sort: cardsSort,
      }),

    placeholderData: keepPreviousData,
    enabled: !!storeId && mlGatePassed,
  });

  useEffect(() => {
    if (page === "dashboard" && storeId && adsQuery.data) {
      void adsQuery.refetch();
    }

  }, [page, storeId]);

  const reportsAdsQuery = useQuery({
    queryKey: ["ads-all", storeId],
    queryFn: () => api.listAds({ storeId: effectiveStoreId }),
    enabled: !!storeId && mlGatePassed && page === "reports",
  });

  useEffect(() => {
    setAdsPage(0);
  }, [filter, search, cardsSort, storeId, pageSize]);

  const permissionsQuery = useQuery({
    queryKey: ["user-permissions", storeId],
    queryFn: () => api.getUserPermissions({ storeId: effectiveStoreId }),
    enabled: !!storeId && mlGatePassed,
  });
  const userPermissions: UserPermissions[] =
    permissionsQuery.data?.users ?? [];
  const userLimit: number = permissionsQuery.data?.user_limit ?? 10;
  const totalUsers: number =
    permissionsQuery.data?.total_users ?? userPermissions.length;

  const roleLabel = isAdmin
    ? "administrador — pode tudo"
    : isStoreManager
      ? "administrador desta conta"
      : "usuário comum";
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

  const canViewReports = isAdmin || (myPermissions?.view_reports ?? false);

  const canAnswerQuestions =
    isAdmin || (myPermissions?.answer_questions ?? false);
  const canUseAnswerSuggestion =
    isAdmin || (myPermissions?.use_answer_suggestion ?? false);
  const canSeeQuestions = canAnswerQuestions || canUseAnswerSuggestion;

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
    enabled: !!storeId && mlGatePassed && canSeeQuestions,
  });
  const pendingQuestions = pendingQuestionsQuery.data?.pending ?? 0;
  const postSaleUnreadQuery = useQuery({
    queryKey: ["post-sale-unread", storeId],
    queryFn: () =>
      api.listPostSaleConversations({
        storeId: effectiveStoreId,
        filter: "unread",
        offset: 0,
        limit: 1,
      }),
    enabled: !!storeId && mlGatePassed && canAnswerQuestions,
    refetchInterval: 30000,
  });
  const postSaleUnread = postSaleUnreadQuery.data?.unread_total ?? 0;

  const canRepublish = canEditIdentity;

  const outdatedCountQuery = useQuery({
    queryKey: ["republish-count", storeId],
    queryFn: () =>
      api.getRepublishCount({ storeId: effectiveStoreId }),
    enabled: !!storeId && mlGatePassed && canRepublish,
  });
  useEffect(() => {
    if (page === "dashboard" && storeId && outdatedCountQuery.data) {
      void outdatedCountQuery.refetch();
    }

  }, [page, storeId]);

  const dispatchTodayQuery = useQuery({
    queryKey: ["dispatch-today", storeId],
    queryFn: () => api.getDispatchToday({ storeId: effectiveStoreId }),
    enabled:
      !!storeId && mlGatePassed && canViewReports && page === "dashboard",
    staleTime: 60_000,
  });

  useEffect(() => {
    if (!session && page !== "home" && page !== "signup") {
      setPage("home");
    }
    if (session && page === "home") {
      setPage("dashboard");
    }
  }, [session, page]);

  function persistSession(user: SessionUser) {
    resetAntiforgeryToken();
    setSession(user);
  }

  function handleEnterSystem() {
    startKeycloakLogin().catch((error: unknown) => {
      console.error("Could not open the Keycloak login page.", error);
    });
  }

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

  }, [session, storesQuery.data, myStores.length]);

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

  }, [session, storesQuery.data, currentStore?.id]);

  function chooseStore(id: string | null) {
    if (!session) return;
    persistSession({ ...session, storeId: id });
    setPage("dashboard");
  }

  const unauthorizedHandledRef = useRef(false);
  useEffect(() => {
    setUnauthorizedHandler(() => {
      if (unauthorizedHandledRef.current) return;
      unauthorizedHandledRef.current = true;
      clearLegacySession();
      resetAntiforgeryToken();
      void queryClient.cancelQueries();
      queryClient.clear();
      setSession(null);
      setPage("home");
    });
    return () => setUnauthorizedHandler(null);
  }, [queryClient]);
  useEffect(() => {
    if (session) unauthorizedHandledRef.current = false;
  }, [session]);

  function handleLogout() {
    clearLegacySession();
    resetAntiforgeryToken();
    void queryClient.cancelQueries();
    queryClient.clear();
    setSession(null);
    setRegistrationAd(null);
    setRegistrationMode(null);
    setConfirmDelete(null);
    setDescriptionAd(null);
    setPage("home");
    void keycloakLogout();
  }

  function openRegistration(ad: Ad | null) {
    setRegistrationAd(ad);

    setRegistrationMode(ad ? startField : null);
    setPage("registration");
  }

  const invalidate = () => {
    queryClient.invalidateQueries({ queryKey: ["ads"] });
    queryClient.invalidateQueries({ queryKey: ["republish-count"] });
  };

  const stageMutation = useMutation({
    mutationFn: async (args: { id: string; stage: Stage }) =>
      await api.setAdStage(args),
    onSuccess: invalidate,
    onError: () => {},
  });

  const deleteMutation = useMutation({
    mutationFn: async (id: string) => await api.deleteAd({ id }),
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

  const ads = adsQuery.data?.ads ?? [];
  const counts = adsQuery.data?.counts ?? {};
  const total = adsQuery.data?.total ?? 0;
  const filteredTotal = adsQuery.data?.filtered_total ?? ads.length;
  const visible = ads;

  const republishCount =
    outdatedCountQuery.data?.count ??
    ads.filter((ad) => ad.template_outdated).length;
  const pageCount = Math.max(1, Math.ceil(filteredTotal / pageSize));
  const currentPage = Math.min(adsPage, pageCount - 1);

  useEffect(() => {
    if (adsQuery.data && adsPage > pageCount - 1) setAdsPage(pageCount - 1);
  }, [adsQuery.data, adsPage, pageCount]);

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

  const bootPending =
    !sessionChecked ||
    (!!session && storesQuery.isPending) ||
    (!!session && !!storeId && !isAdmin && mlConnectionQuery.isPending) ||
    (!!session && mlGatePassed && settingsQuery.isPending) ||
    (!!session &&
      session.role === "comum" &&
      !storeId &&
      !!storesQuery.data &&
      myStores.length === 1) ||
    (!!storeId &&
      mlGatePassed &&
      (adsQuery.isPending ||
        bannerQuery.isPending ||
        permissionsQuery.isPending));
  const [booted, setBooted] = useState(false);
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
        <WaitPopup />
      </div>
    );
  }

  if (page === "signup" && session) {
    return (
      <div
        key={pageAnim.key}
        className={`min-h-screen bg-[var(--bg)] text-[var(--text)] ${pageAnimClass}`}
      >
        <main className="mx-auto flex min-h-screen w-full max-w-xl flex-col items-center justify-center px-4 py-12 text-center">
          <FarolAnimated size={72} className="block h-[72px] w-[72px] shrink-0 rounded-[var(--radius)] shadow-[0_12px_32px_rgb(255_204_0/0.28)] ring-1 ring-black/10" />
          <h1 className="mt-6 text-2xl font-extrabold tracking-tight">
            Você já está logado
          </h1>
          <p className="mt-3 max-w-md leading-relaxed text-[var(--dim)]">
            Para cadastrar uma loja nova, saia da conta atual primeiro e
            depois assine. Se a loja já é sua, é só abrir o painel.
          </p>
          <div className="mt-7 flex flex-col gap-3 sm:flex-row">
            <button
              type="button"
              onClick={() => setPage("dashboard")}
              className="flex min-h-12 items-center justify-center rounded-[var(--radius)] bg-[var(--accent)] px-6 py-3.5 text-base font-extrabold text-[var(--accent-ink)] shadow-sm"
            >
              Acessar o painel
            </button>
            <button
              type="button"
              onClick={handleLogout}
              className="flex min-h-12 items-center justify-center rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-6 py-3.5 text-base font-bold"
            >
              Sair da conta
            </button>
          </div>
        </main>
      </div>
    );
  }

  if (page === "signup" && !session) {
    return (
      <div
        key={pageAnim.key}
        className={`min-h-screen bg-[var(--bg)] text-[var(--text)] ${pageAnimClass}`}
      >
        <SignupPage
          initialPlan={signupPlan}
          appearance={appearance}
          onToggleAppearance={toggleAppearance}
          onBack={() => setPage("home")}
          onEnterSystem={handleEnterSystem}
        />
      </div>
    );
  }

  if (page === "home" && !session) {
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
          loginError={loginError}
          onSubscribe={(plan) => {
            setSignupPlan(plan);
            setPage("signup");
            window.scrollTo({ top: 0 });
          }}
        />
      </div>
    );
  }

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

  if (
    session &&
    storeId &&
    !isAdmin &&
    mlConnectionQuery.data &&
    !mlConnectionQuery.data.link_gate_passed
  ) {
    return (
      <div
        key={pageAnim.key}
        className={`min-h-screen bg-[var(--bg)] text-[var(--text)] ${pageAnimClass}`}
      >
        <MercadoLivreLinkGatePage
          storeId={storeId}
          storeName={currentStore?.name ?? "Sua loja"}
          username={session.username}
          status={mlConnectionQuery.data}
          onLogout={handleLogout}
        />
      </div>
    );
  }

  if (page === "registration") {

    const registrationFlowMode = registrationMode ?? startField;
    return (
      <div
        key={pageAnim.key}
        className={`min-h-screen bg-[var(--bg)] text-[var(--text)] ${pageAnimClass}`}
      >
        {!registrationAd && registrationMode === null ? (
          <RegistrationModePicker
            storeId={effectiveStoreId}
            defaultMode={startField}
            plan={currentPlan}
            canUseAiPhoto={canUseAiPhoto}
            canUseBarcode={canUseBarcode}
            canUseCatalogDispute={canUseCatalogDispute}
            onChoose={setRegistrationMode}
            onBack={() => setPage("dashboard")}
            onLogout={handleLogout}
          />
        ) : registrationFlowMode === "fotos" ? (
          <RegistrationPage
            key={registrationAd?.id ?? "novo"}
            ad={registrationAd}
            storeId={effectiveStoreId}
            photoLimit={photoLimit}
            aiThreshold={aiThreshold}
            catalogPageSize={catalogPageSize}
            startField={registrationFlowMode}
            adTemplate={adTemplate}
            canPublish={canPublish}
            onBack={() => setPage("dashboard")}
            onLogout={handleLogout}
            onSaved={() => {
              invalidate();
              setPage("dashboard");
            }}
          />
        ) : (
          <QuickRegistrationPage
            key={`${registrationFlowMode}-${registrationAd?.id ?? "novo"}`}
            ad={registrationAd}
            storeId={effectiveStoreId}
            mode={registrationFlowMode}
            catalogPageSize={catalogPageSize}
            adTemplate={adTemplate}
            canPublish={canPublish}
            onBack={() => setPage("dashboard")}
            onLogout={handleLogout}
            onSaved={() => {
              invalidate();
              setPage("dashboard");
            }}
          />
        )}
      </div>
    );
  }

  if (page === "settings") {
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
          onBack={() => setPage("dashboard")}
          onLogout={handleLogout}
        />
      </div>
    );
  }

  if (page === "prices" && canValidatePrice) {
    return (
      <div
        key={pageAnim.key}
        className={`min-h-screen bg-[var(--bg)] text-[var(--text)] ${pageAnimClass}`}
      >
        <PriceAnalysisPage
          storeId={effectiveStoreId}
          canChangePrice={canChangePrice}
          pageSize={pricePageSize}
          onBack={() => setPage("dashboard")}
          onLogout={handleLogout}
        />
      </div>
    );
  }

  if (page === "questions" && canSeeQuestions) {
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
          onBack={() => setPage("dashboard")}
          onLogout={handleLogout}
        />
      </div>
    );
  }

  if (page === "post-sale" && canAnswerQuestions) {
    return (
      <div
        key={pageAnim.key}
        className={`min-h-screen bg-[var(--bg)] text-[var(--text)] ${pageAnimClass}`}
      >
        <PostSalePage
          storeId={effectiveStoreId}
          canAnswer={canAnswerQuestions}
          onBack={() => setPage("dashboard")}
          onLogout={handleLogout}
          onOpenDispatch={() => {
            setInitialReport("despachar");
            setPage("reports");
          }}
        />
      </div>
    );
  }

  if (page === "republish" && canRepublish) {
    return (
      <div
        key={pageAnim.key}
        className={`min-h-screen bg-[var(--bg)] text-[var(--text)] ${pageAnimClass}`}
      >
        <RepublishPage
          storeId={effectiveStoreId}
          pageSize={republishPageSize}
          adTemplate={adTemplate}
          onBack={() => setPage("dashboard")}
          onLogout={handleLogout}
        />
      </div>
    );
  }

  if (page === "reports" && canViewReports) {
    return (
      <div
        key={pageAnim.key}
        className={`min-h-screen bg-[var(--bg)] text-[var(--text)] ${pageAnimClass}`}
      >
        <ReportsPage
          key={`${salesFeePercent}-${initialReport}`}
          initialReport={initialReport}
          storeId={effectiveStoreId}
          ads={reportsAdsQuery.data?.ads ?? []}
          salesFeePercent={salesFeePercent}
          canEditMargin={canEditMargin}
          pageSize={reportPageSize}
          onBack={() => setPage("dashboard")}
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
      <header className="bg-[var(--header-bg)] text-[var(--header-text)]">
        <div className="mx-auto w-full max-w-5xl px-4 pt-safe pb-5">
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

          <button
            type="button"
            onClick={() => setFunnelOpen((open) => !open)}
            aria-expanded={funnelOpen}
            aria-controls="dashboard-funnel"
            className="mt-3 flex min-h-11 w-full items-center gap-2 rounded-[var(--radius)] border border-[var(--header-border)] px-3 py-2 text-sm font-bold sm:hidden"
          >
            Funil de anúncios
            <span className="ml-auto rounded-full bg-[var(--accent)] px-2 py-0.5 text-xs font-extrabold text-[var(--accent-ink)]">
              {total}
            </span>
            <ChevronDown
              size={17}
              aria-hidden
              className={`shrink-0 transition-transform ${funnelOpen ? "rotate-180" : ""}`}
            />
          </button>
          <ol
            id="dashboard-funnel"
            className={`${funnelOpen ? "grid" : "hidden"} mt-3 grid-cols-3 gap-x-3 gap-y-3 sm:mt-5 sm:grid sm:grid-cols-6`}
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

          <div className="mt-4 flex flex-col gap-2 sm:mt-5 sm:flex-row sm:flex-wrap">
            <div className="flex gap-2 sm:contents">
              {canCreate ? (
                <button
                  type="button"
                  onClick={() => openRegistration(null)}
                  className="flex min-h-12 flex-1 items-center justify-center gap-2 rounded-[var(--radius)] bg-[var(--accent)] px-4 py-3 text-base font-bold text-[var(--accent-ink)] sm:min-w-44 sm:flex-[2]"
                >
                  <Plus size={20} strokeWidth={2.5} aria-hidden />
                  Novo anúncio
                </button>
              ) : null}
              <button
                type="button"
                onClick={() => setMenuOpen((open) => !open)}
                aria-expanded={menuOpen}
                aria-controls="dashboard-menu"
                aria-label={menuOpen ? "Fechar menu" : "Abrir menu"}
                className="flex min-h-12 flex-1 items-center justify-center gap-2 rounded-[var(--radius)] border border-[var(--header-border)] px-4 py-3 text-base font-bold sm:hidden"
              >
                {menuOpen ? (
                  <X size={19} aria-hidden />
                ) : (
                  <Menu size={19} aria-hidden />
                )}
                Menu
                {pendingQuestions + postSaleUnread + republishCount > 0 ? (
                  <span className="rounded-full bg-[var(--warning-soft)] px-2 py-0.5 text-xs font-extrabold text-[var(--warning)]">
                    {pendingQuestions + postSaleUnread + republishCount}
                  </span>
                ) : null}
                <ChevronDown
                  size={17}
                  aria-hidden
                  className={`shrink-0 transition-transform ${menuOpen ? "rotate-180" : ""}`}
                />
              </button>
            </div>
            <div
              id="dashboard-menu"
              className={`${menuOpen ? "flex" : "hidden"} flex-col gap-2 sm:contents`}
            >
              {session ? (
                <p className="px-1 pt-1 text-xs opacity-70 sm:hidden">
                  Logado como <strong>{session.username}</strong>
                  {` · ${roleLabel}`}
                </p>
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
                onClick={() => setPage("prices")}
                className="flex min-h-12 w-full items-center justify-start gap-2 rounded-[var(--radius)] border border-[var(--header-border)] px-4 py-3 text-base font-bold whitespace-nowrap sm:w-auto sm:flex-1 sm:justify-center"
              >
                <TrendingUp size={19} aria-hidden />
                Análise de preços
              </button>
            ) : null}
            {canSeeQuestions ? (
              <button
                type="button"
                onClick={() => setPage("questions")}
                className="flex min-h-12 w-full items-center justify-start gap-2 rounded-[var(--radius)] border border-[var(--header-border)] px-4 py-3 text-base font-bold whitespace-nowrap sm:w-auto sm:flex-1 sm:justify-center"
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
            {canAnswerQuestions ? (
              <button
                type="button"
                onClick={() => setPage("post-sale")}
                className="flex min-h-12 w-full items-center justify-start gap-2 rounded-[var(--radius)] border border-[var(--header-border)] px-4 py-3 text-base font-bold whitespace-nowrap sm:w-auto sm:flex-1 sm:justify-center"
              >
                <MessageCircle size={19} aria-hidden />
                Pós-venda
                {postSaleUnread > 0 ? (
                  <span className="rounded-full bg-[var(--warning-soft)] px-2 py-0.5 text-xs font-extrabold text-[var(--warning)]">
                    {postSaleUnread} não lida(s)
                  </span>
                ) : null}
              </button>
            ) : null}
            {canViewReports ? (
              <button
                type="button"
                onClick={() => {
                  setInitialReport("despachar");
                  setPage("reports");
                }}
                className="flex min-h-12 w-full items-center justify-start gap-2 rounded-[var(--radius)] border border-[var(--header-border)] px-4 py-3 text-base font-bold whitespace-nowrap sm:w-auto sm:flex-1 sm:justify-center"
              >
                <ListChecks size={19} aria-hidden />
                Relatórios
              </button>
            ) : null}
            {canRepublish && republishCount > 0 ? (
              <button
                type="button"
                onClick={() => setPage("republish")}
                className="flex min-h-12 w-full items-center justify-start gap-2 rounded-[var(--radius)] border border-[var(--warning-border)]/60 bg-[var(--warning-soft)]/15 px-4 py-3 text-base font-bold whitespace-nowrap sm:w-auto sm:flex-1 sm:justify-center"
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
              onClick={() => setPage("settings")}
              className="flex min-h-12 w-full items-center justify-start gap-2 rounded-[var(--radius)] border border-[var(--header-border)] px-4 py-3 text-base font-bold whitespace-nowrap sm:w-auto sm:flex-1 sm:justify-center"
            >
              <Settings size={19} aria-hidden />
              Configurações
            </button>
            <button
              type="button"
              onClick={handleLogout}
              aria-label="Sair da área do admin"
              className="flex min-h-12 w-full items-center justify-start gap-2 rounded-[var(--radius)] border border-[var(--header-border)] px-4 py-3 text-base font-bold whitespace-nowrap sm:w-auto sm:flex-1 sm:justify-center"
            >
              <LogOut size={19} aria-hidden />
              Sair
            </button>
            </div>
          </div>

          {session ? (
            <p className="mt-3 hidden text-xs opacity-70 sm:block">
              Logado como <strong>{session.username}</strong> ·{" "}
              {roleLabel}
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
            <p className="mt-2 hidden items-start gap-1.5 text-xs font-semibold text-[var(--accent-strong)] sm:flex">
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
              <ComboSelect
                caption="Filtrar por etapa"
                captionIcon={<ListFilter size={13} aria-hidden />}
                ariaLabel="Filtrar os anúncios por etapa"
                value={filter}
                onChange={(v) => setFilter(v as Stage | "all")}
                options={[
                  { value: "all", label: `Todos (${total})` },
                  ...STAGES.map((stage) => ({
                    value: stage.key,
                    label: `${stage.label} (${counts[stage.key] ?? 0})`,
                  })),
                ]}
              />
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
        {canViewReports ? (
          <button
            type="button"
            onClick={() => {
              setInitialReport("despachar");
              setPage("reports");
            }}
            className="mb-4 flex w-full items-center gap-3 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-4 py-3.5 text-left"
            aria-label="Abrir produtos para despachar hoje"
          >
            <span className="flex h-11 w-11 shrink-0 items-center justify-center rounded-full bg-[var(--warning-soft)] text-[var(--warning)]">
              <Truck size={21} aria-hidden />
            </span>
            <span className="min-w-0 flex-1">
              <span className="block text-base font-extrabold">
                Despachar hoje
              </span>
              <span className="block truncate text-sm text-[var(--dim)]">
                {dispatchTodayQuery.isPending
                  ? "Lendo vendas concluídas no Mercado Livre…"
                  : dispatchTodayQuery.isError
                    ? "Não foi possível ler as vendas agora — toque para abrir e tentar de novo."
                    : dispatchTodayQuery.data?.local_integration
                      ? "Integração local ativa: sem vendas reais para despachar."
                      : (dispatchTodayQuery.data?.total_units ?? 0) === 0
                        ? "Nenhum produto aguardando despacho hoje."
                        : `${dispatchTodayQuery.data?.total_units ?? 0} unidade(s) em ${dispatchTodayQuery.data?.total_orders ?? 0} pedido(s) pago(s) aguardando despacho.`}
              </span>
            </span>
            {(dispatchTodayQuery.data?.total_units ?? 0) > 0 ? (
              <span className="shrink-0 rounded-full bg-[var(--warning-soft)] px-2.5 py-1 text-sm font-extrabold text-[var(--warning)]">
                {dispatchTodayQuery.data?.total_units}
              </span>
            ) : null}
          </button>
        ) : null}
        {adsQuery.isPending ? (
          <>
            <div className="mb-3">
              <PagerPlaceholder />
            </div>
            <SkeletonCards count={pageSize} />
            <div className="mt-4">
              <PagerPlaceholder />
            </div>
            <WaitPopup />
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
                  onClick={() => openRegistration(null)}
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
                  onEdit={() => openRegistration(ad)}
                  onDelete={() =>
                    openPopupAtTop(() => setConfirmDelete(ad))
                  }

                  onViewDescription={() => setDescriptionAd(ad)}
                  onRepublish={
                    canRepublish && ad.template_outdated
                      ? () => setPage("republish")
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
        <ScreenTutorial storeId={storeId} tutorial="dashboard" />
      ) : null}

      {confirmDelete !== null ? (
        <BodyPortal>
        <div
          className="fixed inset-0 z-50 flex items-end justify-center bg-black/50 p-4 sm:items-center"
          role="dialog"
          aria-modal="true"
          aria-label="Excluir anúncio"
          onClick={(event) => {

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

            if (event.target === event.currentTarget) setDescriptionAd(null);
          }}
        >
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
