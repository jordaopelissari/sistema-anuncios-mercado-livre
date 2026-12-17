# Backend — C# .NET 10, DDD, Dapper + stored procedures (etapa 34)

Só o backend C# vive nesta pasta — e só ele entra na solução
**`SistemaAnuncios.slnx`**. O front é um projeto apartado (pasta
`frontend/`, Vite/React) no mesmo repositório, fora da solução.

## Estrutura (DDD)

```
SistemaAnuncios.slnx      A solução SÓ do backend (Visual Studio 2022 17.13+ / dotnet 10)
global.json               Fixa o SDK .NET 10 (rollForward: latestFeature)
Directory.Build.props     net10.0 + Nullable + ImplicitUsings para os 4 projetos
src/
  MpIa.Domain/            DOMÍNIO: entidades + regras + DTOs + interfaces (não
                          referencia nenhum projeto)
    Domain/Entities.cs      Company, Ad, UserPermission, Credential,
                            CredentialRequest, Settings, CatalogItem,
                            StoredFile + DomainRules
    Dtos/Dtos.cs            Tudo o que trafega na API é DTO — nenhuma
                            entidade sai daqui
    Interfaces/             Interfaces dos serviços e dos repositórios
    QueryResults.cs         Formatos de retorno das routines (AdCounts,
                            PriceAnalysisRow, RepublishItem, SystemCounts)
    AppException.cs         Erro de regra de negócio (vira 400)
  MpIa.Repository/        REPOSITORY: Dapper + procedures (o SQL mora no banco)
    Repository/RepositoryBase.cs   A mecânica reutilizável: abrir conexão,
                            chamar FUNCTION (SELECT * FROM sp_*) ou PROCEDURE
                            (CALL sp_*), parâmetros INOUT, snake_case → PascalCase
    Repository/*Repository.cs     Um repositório por agregado; cada método só
                            declara QUAL rotina chamar e com quais parâmetros
  MpIa.Service/           SERVICE: regras e AutoMapper (referencia Domain +
                          Repository, só pelas interfaces do Domain)
    Service/Mapping/MappingProfile.cs   Entidade → DTO (AutoMapper). Fica aqui
                            — e não no Domain — porque o Domain não pode
                            referenciar o Repository: mapear exigiria os dois
                            lados e criaria referência circular.
    Service/*Service.cs           Ad, Company, User, Settings, Price,
                            Report, System + CacheService (Redis),
                            KeycloakProvisioningService, PasswordService,
                            TokenService (login legado, desligado),
                            ExternalServices (Mercado Livre e IA simulados)
  MpIa.Api/               API: controllers REST, Keycloak, antiforgery, Swagger
                          (referencia Service + Domain)
    Api/Program.cs                 DI, JSON snake_case, CORS, antiforgery,
                            JwtBearer (Keycloak + legado dev), Redis, Swagger
    Api/DatabaseBootstrap.cs       Na subida: schema.sql + procedures.sql e,
                            se o banco estiver vazio, o seed.sql
    Api/KeycloakClaimsTransformation.cs  realm_access.roles → papel
    Api/Controllers/               Um controller por recurso (rotas REST)
    appsettings.json               Auth, Keycloak, Cache, Cors, Passwords
    Dockerfile                     sdk:10.0 → aspnet:10.0
```

## Rotas REST (todas em `/api/...`, JSON snake_case)

| Recurso | Rotas |
|---|---|
| Auth | `GET /api/auth/me` · `POST /api/auth/login` (legado, desligado por padrão) |
| Ads | `GET /api/ads?storeId&stage&search&sort&offset&limit` · `GET /api/ads/{id}` · `POST /api/ads` · `PUT /api/ads/{id}` · `PATCH /api/ads/{id}/stage` · `DELETE /api/ads/{id}` · `POST /api/ads/seed-example` · `POST /api/ads/seed-union-catalog` |
| Relatórios | `GET /api/reports?storeId&report&sort&offset&limit` (a exportação PDF/Excel usa offset 0 + limit total) |
| Republicar | `GET /api/republish/queue` · `GET /api/republish/count` · `POST /api/republish` |
| Companies | `GET /api/companies` · `GET /api/companies/{id}/banner` · `PUT /api/companies/{id}/banner` · `POST /api/companies/{id}/logo` · `POST /api/companies/{id}/manager` · `POST /api/companies/{id}/manager/replace` · `PATCH /api/companies/{id}/active` · `PATCH /api/companies/{id}/manager/access` |
| Usuários | `GET /api/companies/{id}/users` · `POST /api/companies/{id}/users` · `PATCH /api/companies/{id}/users/{username}/permissions` · `GET/POST /api/credentials/requests` · `POST /api/credentials/requests/{id}/resolve` |
| Settings | `GET /api/settings?storeId` · `PUT /api/settings` |
| Preços | `GET /api/prices/analysis?storeId` · `POST /api/prices/corrections` · `POST /api/prices/catalog/seed` · `GET /api/catalog/lookup?mode&code` |
| Sistema | `GET /api/system/integration` · `GET /api/system/status` · `GET /api/system/counts` · `GET /api/system/seed-platform` |
| Arquivos | `GET /api/files/{key}` (público: logos e fotos de exemplo) |
| IA | `POST /api/ai/identify` |
| Sistema | `GET /health` · `GET /antiforgery/token` · `POST /antiforgery/validate` · Swagger em `/swagger` |

Não existe mais o `POST /actions` único: cada recurso tem a sua rota.
O antigo protocolo de actions morreu com o mock na etapa 32.

## Rodar

```powershell
# Na pasta backend/ — só o backend, sem o front:
dotnet build
dotnet run --project src/MpIa.Api
# API em http://localhost:5080 — Swagger em http://localhost:5080/swagger
```

Pré-requisitos: .NET SDK 10 e o Postgres + Keycloak no ar (ou o compose
da infra: `docker compose -f ../docker-compose.infra.yml up -d`).
Sem Keycloak, a API exige Bearer <redacted> em tudo — para dev sem login,
ponha `Auth:ExigirAutenticacao=false` (nunca em produção) ou ligue o
login legado (`Auth:LegacyLogin:Enabled=true`, `POST /api/auth/login`).

## Banco

Todo acesso passa por stored procedure (`database/procedures.sql`):
FUNCTION para consultas e operações que devolvem linhas, PROCEDURE para
comandos. O C# nunca monta SQL de negócio. O bootstrap da subida executa
`schema.sql` + `procedures.sql` e semeia o banco vazio com o `seed.sql`
(340 anúncios, 3 companies, usuários, fotos base64). Ver `database/README.md`.

## Login (Keycloak) e antiforgery

- Quem emite o token é o Keycloak (realm MP-IA, client `mpia-front`,
  público, PKCE S256). A API só valida (Authority + Audience `mpia-api`).
  O papel (`admin`/`comum`) vem de `realm_access.roles`; a loja, do
  atributo `loja` do usuário (mapper no client).
- "Esqueci minha senha" é a página do Keycloak (`reset-credentials`) e
  o e-mail sai pelo SMTP do Keycloak — em dev, MailHog
  (http://localhost:8025). Ver o README principal.
- Antiforgery de verdade: `GET /antiforgery/token` devolve o token e
  grava o cookie revalidador; toda escrita exige o header
  `X-XSRF-TOKEN` + o cookie (`credentials: include` no front).
- Cadastro de usuário no painel também cria o usuário no Keycloak
  (`KeycloakProvisioningService`, via admin-cli + admin do Keycloak).
  Se o provisionamento falhar, a resposta avisa
  (`keycloak_provisioned: false`) e o admin cria o usuário no console
  com a senha gerada.

## Cache / Redis

`Cache:Provider=Memory` (padrão) ou `Redis` (serviço `redis` no compose).
Cacheadas: configurações globais, lista de companies, banner por company e a
contagem da fila de republicação (TTL 60s) — sempre invalidadas na
escrita. O Redis é o que permite réplicas da API (Kubernetes futuro):
ver `k8s/` na raiz.
