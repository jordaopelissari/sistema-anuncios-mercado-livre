# Arquitetura — guia rápido para quem for manter

## A ideia em uma frase

O front fala **REST** com a API (`/api/anuncios`, `/api/lojas`, …),
cada chamada com Bearer do Keycloak + antiforgery real; a API é DDD em
4 projetos e todo SQL vive em procedures no Postgres, chamadas por
Dapper. Não existe mais mock.

## Os projetos

```
backend/SistemaAnuncios.slnx          só C# — o front é projeto apartado
  src/MpIa.Domain/                     entidades + regras (sem dependência)
  src/MpIa.Repository/                 Dapper + RepositoryBase
  src/MpIa.Service/                    serviços + DTOs + AutoMapper
  src/MpIa.Api/                        controllers + Program.cs
frontend/                              React + Vite (apartado)
database/                              schema.sql, procedures.sql, seed.sql
keycloak/                              realm MP-IA
k8s/                                   manifests básicos
```

### Domain — `MpIa.Domain`

Entidades (`Loja`, `Anuncio`, `Configuracao`, `Credencial`, …) e regras
puras (`RegrasDominio`): quando um anúncio está com a identidade
desatualizada, quais liberações um super usuário novo recebe, etc.
Não conhece banco, HTTP nem DTO.

### Repository — `MpIa.Repository`

Dapper + Npgsql. A base reutilizável é `RepositoryBase`:

- `QueryFunctionAsync<T>` / `QueryFunctionSingleOrDefaultAsync<T>` /
  `QueryFunctionScalarAsync<T>` — `SELECT * FROM sp_*` (FUNCTION).
- `ExecuteProcedureAsync` — `CALL sp_*` (PROCEDURE), com `DynamicParameters`
  para os `INOUT` (ex.: o id criado por `sp_anuncio_criar`).
- `DefaultTypeMap.MatchNamesWithUnderscores = true` no construtor
  estático: coluna `photo_key` casa com a propriedade `PhotoKey`.

**Regra de ouro:** o C# nunca monta SQL — só chama procedures por nome.
Todo SQL de negócio vive em `database/procedures.sql`:

- **FUNCTION** para o que devolve linhas (o Postgres não devolve result
  set de PROCEDURE sem refcursor, e o Dapper não consome refcursor).
- **PROCEDURE** para comandos, com `INOUT` quando devolvem valor.
- Ordenação e paginação acontecem no SQL (`ORDER BY … OFFSET … LIMIT`),
  antes do corte da página — nunca no C# nem no front.

### Service — `MpIa.Service`

Serviços com as regras de cada recurso (`AnuncioService`,
`LojaService`, `PrecoService`, `RelatorioService`, `SistemaService`,
…). Cada serviço recebe repositórios + `IMapper` e devolve **DTOs** —
nunca entidades. O `MappingProfile` (AutoMapper) separa a entidade do
objeto transacional (nomes PT no banco → EN no C#, snake_case no JSON).

Serviços externos (simulados, determinísticos): `MercadoLivreService`
(publicação/correção de preço no ML — a publicação real continua fora
da API) e `IaCatalogacaoService` (identificação por foto/SKU via
catálogo). `SenhaService` (SHA-256 `painel-ml-mvp-v1:senha`, a mesma
fórmula dos hashes do seed) e `TokenService` (só o login legado dev).
`CacheService` abstrai Memory/Redis; `KeycloakProvisioningService`
cria o usuário no Keycloak via Admin API quando o admin cadastra alguém.

### Api — `MpIa.Api`

Controllers REST finos (um por recurso), `Program.cs` com:

- JSON **snake_case** global; query params em camelCase (binding).
- JWT do Keycloak (Authority + Audience `mpia-api`); papel via
  `realm_access.roles` → claim `papel` (`KeycloakClaimsTransformation`);
  loja via atributo `loja` do usuário (mapper no client `mpia-front`).
- Antiforgery real: `GET /antiforgery/token` + `AutoValidateAntiforgeryTokenAttribute`
  global; `POST /antiforgery/validate` para testar.
- CORS `Front` com `AllowCredentials` (o cookie antiforgery viaja junto).
- `DatabaseBootstrap`: retry no Postgres, roda schema + procedures e
  semeia se o banco estiver vazio (sem lojas).
- `AppException` → 400 com `{ error }`; `FallbackPolicy` exige
  autenticação por padrão (`Auth:ExigirAutenticacao`, true).

## O front

`frontend/src/api/client.ts` é o cliente REST tipado (mesmos nomes de
método de antes: `listAds`, `getStores`, …); `src/api/types.ts` é o
contrato do protocolo (snake_case). `src/lib/space-sdk/client.ts`
resolve a base URL em tempo de execução (override da tela Integração >
`/config.json` > `VITE_API_BASE_URL` > `http://localhost:5080`), pede o
token antiforgery (só em memória) e renova o access token com o
refresh_token em 401. `src/lib/keycloak.ts` faz o login PKCE, o logout
SSO e a URL de "esqueci minha senha". Não há mais `server/`, `data/` nem
`POST /actions`.

## Banco e seed

`database/schema.sql` (idempotente, `IF NOT EXISTS`, com upgrade de
volumes antigos), `database/procedures.sql` (todas as FUNCTIONs e
PROCEDUREs) e `database/seed.sql` (idempotente, `ON CONFLICT DO NOTHING`:
340 anúncios, 3 lojas, usuários com hashes, liberações, configurações,
catálogos, 18 arquivos base64). O seed entra pelo
`/docker-entrypoint-initdb.d/` (01/02/03) **e** pelo bootstrap da API
quando o banco está vazio. Ver `database/README.md`.

## Keycloak

Realm MP-IA (`keycloak/realm-export/MP-IA-realm.json`): clients
`mpia-front` (público, PKCE S256) e `mpia-api` (bearer-only), mapper
`loja` no token, SMTP (MailHog em dev) para o e-mail de recuperação de
senha, `resetPasswordAllowed: true`. O realm é importado nativamente
pelo Keycloak na primeira subida (`--import-realm`, volume
`keycloak/realm-export`); se o banco do Keycloak já existe, o import
não reaplica — recrie o volume (`down -v`) ou reimporte pelo console.
Tema de login próprio `mpia` (`keycloak/themes/mpia`,
`loginTheme: mpia`).

## Redis e Kubernetes

`Cache:Provider` = `Memory` (padrão) ou `Redis`. Cacheados: configurações,
companies, banner, contagem de republicação (TTL 60 s), invalidados na
escrita. Listas de anúncios não são cacheadas. O Redis deixa a API
stateless (o token antiforgery usa cookie + token em memória no front,
sem sessão no servidor), pronta para réplicas — por isso os manifests
básicos em `k8s/` (namespace, ConfigMap, Deployments/Services da API,
do front e do Redis, StatefulSet do Postgres, Deployment do Keycloak,
Ingress). São ponto de partida: faltam Secrets de verdade, TLS,
persistência do Keycloak e HPA antes de produção.

## O que mudou na etapa 32 (vs. etapa 31)

- Front e backend separados: `.slnx` só C#, front apartado.
- .NET 8 → .NET 10; EF Core removido; tudo via procedures + Dapper.
- Mock removido por completo (TS, `mock.json`, `isMockEnabled`); seed no
  banco via compose.
- Login próprio por hash → página do Keycloak, com e-mail de recuperação
  de senha (SMTP/MailHog em dev).
- `POST /actions` → rotas REST independentes por recurso.
- Antiforgery real (antes: token fixo/desligado fora do mock).
- Base URL configurável em tempo de execução (tela Integração /
  `config.json` / `VITE_API_BASE_URL`).
- DTOs em tudo, com AutoMapper.
- Redis opcional (Memory por padrão) + manifests k8s básicos.
