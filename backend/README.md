# Backend — C# .NET 10, DDD, Dapper + stored procedures (etapa 32)

Só o backend C# vive nesta pasta — e só ele entra na solução
**`SistemaAnuncios.slnx`**. O front é um projeto apartado (pasta
`frontend/`, Vite/React) no mesmo repositório, fora da solução.

## Estrutura (DDD)

```
SistemaAnuncios.slnx      A solução SÓ do backend (Visual Studio 2022 17.13+ / dotnet 10)
global.json               Fixa o SDK .NET 10 (rollForward: latestFeature)
Directory.Build.props     net10.0 + Nullable + ImplicitUsings para os 4 projetos
src/
  MpIa.Domain/            DOMÍNIO: entidades + regras (nada de banco/HTTP)
    Domain/Entities.cs      Loja, Anuncio, LiberacaoUsuario, Credencial,
                            SolicitacaoCredencial, Configuracao,
                            CatalogoConsulta, Arquivo + RegrasDominio
  MpIa.Repository/        REPOSITORY: Dapper + procedures (o SQL mora no banco)
    Repository/RepositoryBase.cs   A mecânica reutilizável: abrir conexão,
                            chamar FUNCTION (SELECT * FROM sp_*) ou PROCEDURE
                            (CALL sp_*), parâmetros INOUT, snake_case → PascalCase
    Repository/*Repository.cs     Um repositório por agregado; cada método só
                            declara QUAL rotina chamar e com quais parâmetros
  MpIa.Service/           SERVICE: regras, DTOs e AutoMapper
    Service/Dtos/Dtos.cs           Tudo o que trafega na API é DTO — nenhuma
                            entidade sai daqui
    Service/Mapping/MappingProfile.cs   Entidade → DTO (AutoMapper)
    Service/*Service.cs           Anuncio, Loja, Usuario, Configuracao,
                            Preco, Relatorio, Sistema + CacheService (Redis),
                            KeycloakProvisioningService, SenhaService,
                            TokenService (login legado, desligado),
                            ServicosExternos (Mercado Livre e IA simulados)
  MpIa.Api/               API: controllers REST, Keycloak, antiforgery, Swagger
    Api/Program.cs                 DI, JSON snake_case, CORS, antiforgery,
                            JwtBearer (Keycloak + legado dev), Redis, Swagger
    Api/DatabaseBootstrap.cs       Na subida: schema.sql + procedures.sql e,
                            se o banco estiver vazio, o seed.sql
    Api/KeycloakClaimsTransformation.cs  realm_access.roles → papel
    Api/Controllers/               Um controller por recurso (rotas REST)
    appsettings.json               Auth, Keycloak, Cache, Cors, Senhas
    Dockerfile                     sdk:10.0 → aspnet:10.0
```

## Rotas REST (todas em `/api/...`, JSON snake_case)

| Recurso | Rotas |
|---|---|
| Auth | `GET /api/auth/me` · `POST /api/auth/login` (legado, desligado por padrão) |
| Anúncios | `GET /api/anuncios?storeId&stage&search&sort&offset&limit` · `GET /api/anuncios/{id}` · `POST /api/anuncios` · `PUT /api/anuncios/{id}` · `PATCH /api/anuncios/{id}/estagio` · `DELETE /api/anuncios/{id}` · `POST /api/anuncios/seed-exemplo` · `POST /api/anuncios/seed-catalogo-uniao` |
| Relatórios | `GET /api/relatorios?storeId&report&sort&offset&limit` (a exportação PDF/Excel usa offset 0 + limit total) |
| Republicar | `GET /api/republicar/fila` · `GET /api/republicar/contagem` · `POST /api/republicar` |
| Lojas | `GET /api/lojas` · `GET /api/lojas/{id}/banner` · `PUT /api/lojas/{id}/banner` · `POST /api/lojas/{id}/logo` · `POST /api/lojas/{id}/gestor` · `POST /api/lojas/{id}/gestor/trocar` · `PATCH /api/lojas/{id}/ativa` · `PATCH /api/lojas/{id}/gestor/acesso` |
| Usuários | `GET /api/lojas/{id}/usuarios` · `POST /api/lojas/{id}/usuarios` · `PATCH /api/lojas/{id}/usuarios/{username}/permissoes` · `GET/POST /api/credenciais/solicitacoes` · `POST /api/credenciais/solicitacoes/{id}/resolver` |
| Configurações | `GET /api/configuracoes?storeId` · `PUT /api/configuracoes` |
| Preços | `GET /api/precos/analise?storeId` · `POST /api/precos/correcoes` · `POST /api/precos/catalogo/seed` · `GET /api/catalogo/lookup?mode&code` |
| Sistema | `GET /api/sistema/integracao` · `GET /api/sistema/status` · `GET /api/sistema/contagens` · `GET /api/sistema/seed-plataforma` |
| Arquivos | `GET /api/arquivos/{key}` (público: logos e fotos de exemplo) |
| IA | `POST /api/ia/identificar` |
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
(340 anúncios, 3 lojas, usuários, fotos base64). Ver `database/README.md`.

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
Cacheadas: configurações globais, lista de lojas, banner por loja e a
contagem da fila de republicação (TTL 60s) — sempre invalidadas na
escrita. O Redis é o que permite réplicas da API (Kubernetes futuro):
ver `k8s/` na raiz.
