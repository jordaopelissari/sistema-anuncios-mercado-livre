import { useState } from "react";
import { ArrowLeft, ClipboardList, FileCode2, GraduationCap, Link2, ListChecks, LogOut, ShieldCheck, SlidersHorizontal, Store, Users } from "lucide-react";
import { type PaginationConfig } from "../../components/shared";
import { AdTemplateSettings } from "./AdTemplateSettings";
import { BannerSettings } from "./BannerSettings";
import { CadastroSettings } from "./CadastroSettings";
import { LimitesSettings } from "./LimitesSettings";
import { LockedSettingsCard } from "./LockedSettingsCard";
import { MyPermissionsCard } from "./MyPermissionsCard";
import { SettingsSection } from "./SettingsSection";
import { UsersSettings } from "./UsersSettings";
import { PaginationSettings } from "./PaginacaoSettings";
import { MercadoLivreConnectionCard } from "../integracao/MercadoLivreConnectionCard";
import { TutorialSettings } from "./TutorialSettings";
import { ConnectionSettings } from "./ConnectionSettings";
import { planName } from "../planos/plans";
import { ScreenTutorial } from "../tutorial/ScreenTutorial";
import { permissionsFor, type AdTemplate, type Banner, type Page, type SessionUser, type StartField, type UserPermissions } from "../../lib/app-helpers";

export function SettingsPage(props: {
  banner: Banner;
  storeId: string;
  startField: StartField;
  adTemplate: AdTemplate;
  pagination: PaginationConfig;
  photoLimit: number;
  photoLimitMax: number;
  aiThreshold: number;
  session: SessionUser | null;
  userPermissions: UserPermissions[];
  userLimit: number;
  totalUsers: number;
  canEditIdentity: boolean;
  canEditBanner: boolean;
  plan: string;
  isStoreManager: boolean;
  managerUsername: string;
  onBack: () => void;
  onLogout: () => void;
}) {
  const myPerms = props.session
    ? permissionsFor(props.userPermissions, props.session.username)
    : null;
  // The "Paginações" section has NO release of its own and is now
  // ALWAYS shown: the cards pagination comes with seeing the ads,
  // which every user does. Only the PRICE pagination inside it is
  // conditional — it appears with a price release (validate prices
  // or change prices) — and the REPORTS pagination, which appears
  // with the reports release (view_reports) and stays hidden
  // without it, like the reports themselves. The REPUBLISH
  // pagination follows the identity release: it only appears for
  // whoever holds edit_identity, like the bulk-republish function
  // itself.
  const showCardsPagination = true;
  const showPricePagination =
    (myPerms?.validate_price ?? false) || (myPerms?.change_price ?? false);
  const showReportsPagination = myPerms?.view_reports ?? false;
  const showRepublishPagination = myPerms?.edit_identity ?? false;
  // Searching catalog sheets comes with registering ads, which every
  // user of the company does — always visible, like the cards.
  const showCatalogPagination = true;
  const showPaginacoes =
    showCardsPagination ||
    showPricePagination ||
    showReportsPagination ||
    showRepublishPagination ||
    showCatalogPagination;
  // Which function is open — none when the page arrives, one at a time.
  const [openSection, setOpenSection] = useState<string | null>(null);
  const toggle = (id: string) =>
    setOpenSection((current) => (current === id ? null : id));

  return (
    <>
      {/* Page top bar — same container and alignment as the other pages. */}
      <div className="bg-[var(--header-bg)] text-[var(--header-text)]">
        <div className="mx-auto w-full max-w-5xl px-4 pt-safe pb-5">
          <div className="mt-4 flex items-center gap-3">
            <button
              type="button"
              onClick={props.onBack}
              aria-label="Voltar à página inicial do painel"
              className="group flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--header-border)] px-3 py-2 text-sm font-bold"
            >
              <ArrowLeft
                size={16}
                aria-hidden
                className="transition-transform duration-200 group-hover:-translate-x-1"
              />
              Voltar
            </button>
            <div className="min-w-0 flex-1">
              <h1 className="truncate text-lg leading-tight font-extrabold">
                Configurações
              </h1>
              <p className="truncate text-xs opacity-70">
                {props.isStoreManager
                  ? "Você é o administrador desta conta · Toque numa função para abrir — uma de cada vez."
                  : "Toque numa função para abrir — suas liberações."}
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

      <main className="mx-auto w-full max-w-5xl px-4 pt-5 pb-10">
        <div className="mx-auto flex w-full max-w-2xl flex-col gap-3">
          {props.isStoreManager ? (
            <p className="flex items-start gap-2 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-4 py-3 text-sm leading-relaxed">
              <ShieldCheck
                size={17}
                aria-hidden
                className="mt-0.5 shrink-0 text-[var(--success)]"
              />
              <span>
                <strong>Você é o administrador desta conta</strong> — o super
                usuário de controle dela. É você quem faz as liberações
                aqui, e somente você: mais ninguém libera função nesta
                conta.
              </span>
            </p>
          ) : null}

          <SettingsSection
            icon={<Store size={17} aria-hidden />}
            title="Loja e banner"
            summary={
              props.canEditBanner
                ? "Nome, frase e logo do banner da loja."
                : "Só com a liberação do banner — quem libera é o super usuário da conta."
            }
            locked={!props.canEditBanner}
            open={openSection === "banner"}
            onToggle={() => toggle("banner")}
          >
            {props.canEditBanner ? (
              <BannerSettings
                key={`${props.banner.store_name}|${props.banner.logo}|${props.banner.custom_logo_url ?? ""}`}
                banner={props.banner}
              />
            ) : (
              <LockedSettingsCard
                title="Loja e banner"
                text="O nome da loja, a frase e o logo do banner mudam com a liberação “Mudar o banner da loja”. Quem libera é o super usuário de controle desta conta, na função de usuários e liberações."
              />
            )}
          </SettingsSection>


          <SettingsSection
            icon={<Link2 size={17} aria-hidden />}
            title="Mercado Livre"
            summary={
              props.isStoreManager
                ? "Conexão da conta da loja, importação dos anúncios e última sincronização."
                : "Status da conexão da loja com o Mercado Livre."
            }
            open={openSection === "mercado-livre"}
            onToggle={() => toggle("mercado-livre")}
          >
            <MercadoLivreConnectionCard
              storeId={props.storeId}
              canManage={
                props.isStoreManager &&
                (myPerms?.connect_mercado_livre ?? false)
              }
            />
          </SettingsSection>

          <SettingsSection
            icon={<ClipboardList size={17} aria-hidden />}
            title="Cadastro padrão"
            summary={
              props.isStoreManager
                ? "Como o cadastro recebe a peça: fotos, SKU ou código de barras."
                : "Padrão da conta — só o super usuário altera."
            }
            locked={!props.isStoreManager}
            open={openSection === "cadastro"}
            onToggle={() => toggle("cadastro")}
          >
            {props.isStoreManager ? (
              <CadastroSettings startField={props.startField} />
            ) : (
              <LockedSettingsCard
                title="Cadastro padrão"
                text={`O campo inicial do cadastro (fotos, código de barras ou SKU) é um padrão da conta — quem define é o super usuário de controle dela (hoje: ${props.managerUsername}).`}
              />
            )}
          </SettingsSection>

          {showPaginacoes ? (
            <SettingsSection
              icon={<ListChecks size={17} aria-hidden />}
              title="Paginações"
              summary={
                props.isStoreManager
                  ? "Itens por página das listas: os cards do painel, a análise de preços, os relatórios, a fila de republicação e a busca de fichas do catálogo."
                  : "Itens por página das listas que você pode ver — quem define é o super usuário da conta."
              }
              locked={!props.isStoreManager}
              open={openSection === "paginacao"}
              onToggle={() => toggle("paginacao")}
            >
              <PaginationSettings
                key={`${props.pagination.page_size}|${props.pagination.price_page_size}|${props.pagination.report_page_size}|${props.pagination.republish_page_size}|${props.pagination.catalog_page_size}`}
                pageSize={props.pagination.page_size}
                pricePageSize={props.pagination.price_page_size}
                reportPageSize={props.pagination.report_page_size}
                republishPageSize={props.pagination.republish_page_size}
                catalogPageSize={props.pagination.catalog_page_size ?? 5}
                editable={props.isStoreManager}
                showCards={showCardsPagination}
                showPrice={showPricePagination}
                showReports={showReportsPagination}
                showRepublish={showRepublishPagination}
                showCatalog={showCatalogPagination}
                managerUsername={props.managerUsername}
              />
            </SettingsSection>
          ) : null}

          <SettingsSection
            icon={<SlidersHorizontal size={17} aria-hidden />}
            title="Limites das funções"
            summary={
              props.isStoreManager
                ? "Fotos por anúncio e acerto mínimo da IA de visão."
                : "Limites da conta — só o super usuário altera."
            }
            locked={!props.isStoreManager}
            open={openSection === "limites"}
            onToggle={() => toggle("limites")}
          >
            {props.isStoreManager ? (
              <LimitesSettings
                key={`${props.photoLimit}|${props.photoLimitMax}|${props.aiThreshold}`}
                storeId={props.storeId}
                photoLimit={props.photoLimit}
                photoLimitMax={props.photoLimitMax}
                aiThreshold={props.aiThreshold}
                mode="conta"
                intro=""
                canEditPhotos={myPerms?.edit_photo_limit ?? false}
                canEditAi={myPerms?.edit_ai_threshold ?? false}
              />
            ) : (
              <LockedSettingsCard
                title="Limites das funções"
                text={`Os limites das funções (fotos por anúncio, acerto mínimo da IA) são definidos pelo super usuário de controle desta conta (hoje: ${props.managerUsername}) — e ele só mexe neles com a liberação do admin da ferramenta para cada um.`}
              />
            )}
          </SettingsSection>

          <SettingsSection
            icon={<FileCode2 size={17} aria-hidden />}
            title="Identidade visual dos anúncios (HTML)"
            summary={
              props.canEditIdentity
                ? "O HTML único que monta a descrição dos anúncios."
                : "Precisa da liberação de identidade visual do super usuário."
            }
            locked={!props.canEditIdentity}
            open={openSection === "identidade"}
            onToggle={() => toggle("identidade")}
          >
            {props.canEditIdentity ? (
              <AdTemplateSettings
                key={`${props.adTemplate.enabled}|${props.adTemplate.html.length}`}
                template={props.adTemplate}
              />
            ) : (
              <LockedSettingsCard
                title="Identidade visual dos anúncios (HTML)"
                text="Seu usuário não pode mexer na identidade visual dos anúncios. Quem libera é o super usuário de controle desta conta, na função de usuários e liberações."
              />
            )}
          </SettingsSection>

          {props.isStoreManager ? (
            <SettingsSection
              icon={<Users size={17} aria-hidden />}
              title="Usuários e liberações"
              summary={`${props.totalUsers} de ${props.userLimit} usuários nesta conta · busque pelo nome para mexer nas liberações.`}
              open={openSection === "usuarios"}
              onToggle={() => toggle("usuarios")}
            >
              <UsersSettings
                storeId={props.storeId}
                users={props.userPermissions}
                userLimit={props.userLimit}
                totalUsers={props.totalUsers}
                canManage
                canRegister
                editableUsername=""
                lockedNote=""
                managerUsername={props.managerUsername}
                currentUsername={props.session?.username ?? ""}
                isPlatformAdmin={props.session?.role === "admin"}
              />
            </SettingsSection>
          ) : myPerms ? (
            <SettingsSection
              icon={<ShieldCheck size={17} aria-hidden />}
              title="Suas permissões"
              summary={`O que o super usuário (${props.managerUsername}) liberou para o seu usuário.`}
              open={openSection === "usuarios"}
              onToggle={() => toggle("usuarios")}
            >
              <MyPermissionsCard permissions={myPerms} />
            </SettingsSection>
          ) : null}

          <SettingsSection
            icon={<ShieldCheck size={17} aria-hidden />}
            title="Plano e forma de conexão"
            summary={`Plano ${planName(props.plan)} · como você entra e o duplo fator.`}
            open={openSection === "conexao"}
            onToggle={() => toggle("conexao")}
          >
            <ConnectionSettings
              key={`${props.session?.username ?? ""}|${myPerms?.connection_method ?? ""}|${myPerms?.second_factor ?? ""}`}
              storeId={props.storeId}
              username={props.session?.username ?? ""}
              plan={props.plan}
              permissions={myPerms}
            />
          </SettingsSection>

          <SettingsSection
            icon={<GraduationCap size={17} aria-hidden />}
            title="Mensagens de tutorial"
            summary="Reabilite as explicações de cada tela para ver de novo como tudo funciona."
            open={openSection === "tutoriais"}
            onToggle={() => toggle("tutoriais")}
          >
            <TutorialSettings storeId={props.storeId} />
          </SettingsSection>
        </div>
      </main>
      <ScreenTutorial storeId={props.storeId} tutorial="configuracoes" />
    </>
  );
}
