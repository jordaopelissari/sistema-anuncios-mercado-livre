# Sistema de Anúncios Mercado Livre

[![CI](https://github.com/jordaopelissari/sistema-anuncios-mercado-livre/actions/workflows/ci.yml/badge.svg)](https://github.com/jordaopelissari/sistema-anuncios-mercado-livre/actions/workflows/ci.yml)

Front React, backend C# (.NET 10), banco PostgreSQL, Keycloak e Redis —
**no mesmo repositório, mas em projetos separados**: a solução C#
(`backend/SistemaAnuncios.slnx`) contém só o backend; o front é um
projeto apartado (Vite/React), com README e `.env` próprios.

## O que é

Ferramenta de publicações para lojas de autopeças (e outras): cadastro de
anúncios em 6 passos, análise de preços contra o Mercado Livre,
relatórios com exportação PDF/Excel, republicação em massa quando a
identidade visual muda, liberações por usuário e administração de lojas
pelo admin da plataforma. A integração com o Mercado Livre é real
(OAuth por loja, importação, webhook + reconciliação, publicação,
perguntas e price_to_win) atrás da chave
`MercadoLivre:UseLocalIntegration` — `true` é o mock de desenvolvimento,
`false` é produção com a loja conectada. Plano, arquitetura e
pendências em [docs/integracao-ml.md](docs/integracao-ml.md).

## Como rodar (Docker — o jeito principal)

```bash
# 1. Infra: Postgres + Keycloak + MailHog
docker compose -f docker-compose.infra.yml up -d

# 2. App: API + front + Redis
docker compose -f docker-compose.app.yml up -d --build
```

| Serviço | Endereço |
| --- | --- |
| Front | http://localhost:5173 |
| API | http://localhost:5080 (Swagger: /swagger) |
| Keycloak | http://localhost:8080 (console: admin / admin) |
| MailHog (e-mails do Keycloak) | http://localhost:8025 |
| Postgres | localhost:5432 (mpia / mpia) |
| Redis | localhost:6379 |

Para subir tudo de uma vez:

```bash
docker compose -f docker-compose.infra.yml -f docker-compose.app.yml up -d --build
```

Para parar (app antes da infra, senão o Docker reclama da rede em uso):

```bash
docker compose -f docker-compose.app.yml down
docker compose -f docker-compose.infra.yml down
# apagar também os dados do banco: docker compose -f docker-compose.infra.yml down -v
```

> **Sem Docker nem `dotnet` neste ambiente de desenvolvimento do agente** —
> o `docker compose up` e o `dotnet build` são confirmação do Jordao
> após o `git pull`.

## Integração contínua (GitHub Actions)

A cada push e a cada pull request na `main`, o workflow `.github/workflows/ci.yml`
roda 5 jobs — todos têm que passar para a versão estar saudável:

| Job | O que verifica |
| --- | --- |
| `validate` | YAML de todos os `.yml`/`.yaml` do repo + `docker compose config -q` dos dois composes (sem subir nada) |
| `frontend` | `npm ci` + `npm run typecheck` + `npm run build` em `frontend/` (Node 22) |
| `backend` | `dotnet build backend/SistemaAnuncios.slnx -c Release` (.NET 10) |
| `database` | Sobe um Postgres 16 e roda `database/schema.sql`, `procedures.sql` e `seed.sql` em ordem, conferindo o seed: 340 anúncios, 3 lojas, 18 arquivos |
| `infra-smoke` | Sobe o `docker-compose.infra.yml` de verdade e espera o Keycloak ficar healthy em `/health/ready`, conferindo o realm MP-IA e o MailHog |

O selo no topo deste README mostra o estado da `main` (verde = saudável).
Para ver uma falha: no GitHub, aba **Actions** → clique na execução vermelha →
o job que falhou mostra o log com o erro. O CI só valida — nada aqui publica
ou toca em produção.

## Como rodar (desenvolvimento local)

```bash
# Backend (precisa do .NET 10 SDK)
cd backend
dotnet build
dotnet run --project src/MpIa.Api   # http://localhost:5080

# Front (precisa do Node 22+)
cd frontend
npm install
npm run dev                        # http://localhost:5173
```

A infra (Postgres + Keycloak + MailHog) continua vindo do
`docker-compose.infra.yml`.

## Seed — os dados entram quando o compose sobe

Na primeira subida com o volume do banco vazio, o Postgres roda sozinho,
em ordem: `database/schema.sql`, `database/procedures.sql` e
`database/seed.sql` (via `/docker-entrypoint-initdb.d/`). O seed é
idempotente (`ON CONFLICT DO NOTHING`) e preserva **todos os dados
existentes**: 340 anúncios de exemplo (300 da União + 40 da Istranhu),
3 lojas (União Auto Peças, Istranhu Auto Peças, Veste Bem Modas),
usuários, liberações, configurações, catálogos e as 18 fotos de exemplo
em base64 (tabela `arquivos`).

Se o banco já existia (volume antigo), a API também semeia na subida:
o bootstrap (`DatabaseBootstrap`) roda schema + procedures e insere o
seed quando não há nenhuma loja. O `schema.sql` faz upgrade de volumes
antigos (remove as colunas do mock, que não existe mais).

## Login — a página é a do Keycloak

Não há mais formulário de usuário/senha neste aplicativo. O botão
"Entrar com Keycloak" leva para a página de login do Keycloak (realm
MP-IA, client público `mpia-front`, Authorization Code + PKCE S256).
O Keycloak devolve o navegador para o front com um código, o front troca
o código pelo token e a API valida o JWT (`mpia-api` como audience).

- **"Esqueci minha senha"** abre a página de redefinição do Keycloak, que
  envia o e-mail de recuperação pelo SMTP configurado no realm. Em dev, o
  SMTP é o MailHog — o e-mail aparece em http://localhost:8025. Para
  e-mail de verdade, troque o SMTP no realm
  (`keycloak/realm-export/MP-IA-realm.json`, `smtpServer`) ou as variáveis
  `KC_SMTP_*` do compose da infra.
- Admins da plataforma: `otavio.admin` (otavioafc@gmail.com) e
  `jordao.admin` (jorspaum@hotmail.com), contas separadas das de loja,
  sem senha no git — primeiro acesso em `docs/admins-plataforma.md`.
  Contas de exemplo das lojas: `otavio` (super usuário da União),
  `jordao` (União, só vê), `douglas` (super usuário da Istranhu),
  `joao` (Istranhu, sem liberações). As senhas ficam no Keycloak.
- Quando o admin cadastra um usuário no painel, a API tenta criar o
  usuário no Keycloak (Admin API) com a senha gerada; se não conseguir,
  a resposta avisa (`keycloak_provisioned: false`) e o admin cria no
  console do Keycloak com a senha mostrada na tela.
- **Identidade visual única**: home pública, login do Keycloak e
  painel logado usam a mesma identidade leve e clean (branch
  `refazendo-identidade-visual`, design system da skill UI/UX Pro
  Max: fundo `#f8fafc`, superfícies brancas, texto `#1e293b`,
  amarelo `#ffcc00` de destaque, fonte Plus Jakarta Sans, raio
  14px). O painel pode trocar para "preto" em Configurações; home
  e login são sempre claros. O login usa o tema `mpia`
  (`keycloak/themes/mpia`, montado em `/opt/keycloak/themes`). O
  import do realm só roda com o banco do Keycloak vazio, então o
  serviço one-shot `keycloak-realm-theme` do compose da infra
  reaplica `loginTheme=mpia` no realm MP-IA a cada subida — realm
  antigo em volume existente ganha o tema sem precisar destruir
  volume. Se o login ainda aparecer com a cara padrão do Keycloak,
  rode `docker compose -f docker-compose.infra.yml up -d` de novo
  (o job roda e sai) e confira
  `docker compose -f docker-compose.infra.yml logs keycloak-realm-theme`.
- Existe um login legado por hash (`POST /api/auth/login`) só como
  fallback de desenvolvimento — **desligado por padrão**
  (`Auth:LegacyLogin:Enabled=false`, devolve 410).

## API — rotas REST independentes

Cada recurso tem a sua rota (nada de um único `POST /actions`):

| Recurso | Rotas |
| --- | --- |
| Anúncios | `GET /api/anuncios`, `POST`, `GET /{id}`, `PUT /{id}`, `PATCH /{id}/estagio`, `DELETE /{id}`, `POST /seed-exemplo`, `POST /seed-catalogo-uniao` |
| Lojas | `GET /api/lojas`, `GET /{id}/banner`, `PUT /{id}/banner`, `POST /{id}/logo`, `POST /{id}/gestor`, `POST /{id}/gestor/trocar`, `PATCH /{id}/ativa`, `PATCH /{id}/gestor/acesso`, `GET /{id}/usuarios`, `POST /{id}/usuarios`, `PATCH /{id}/usuarios/{username}/permissoes` |
| Credenciais | `GET /api/credenciais/solicitacoes`, `POST`, `POST /{id}/resolver` |
| Configurações | `GET /api/configuracoes`, `PUT` |
| Preços | `GET /api/precos/analise`, `POST /api/precos/correcoes`, `POST /api/precos/catalogo/seed` |
| Relatórios | `GET /api/relatorios` |
| Republicação | `GET /api/republicar/fila`, `GET /api/republicar/contagem`, `POST /api/republicar` |
| Sistema | `GET /api/sistema/integracao`, `GET /api/sistema/status`, `GET /api/sistema/seed-plataforma` |
| Catálogo / IA | `GET /api/catalogo/lookup`, `POST /api/ia/identificar` |
| Arquivos | `GET /api/arquivos/{key}` (fotos do banco) |
| Auth | `GET /api/auth/me`, `POST /api/auth/login` (legado, desligado) |

Tudo trafega como **DTO** (AutoMapper separa a entidade do objeto
transacional) e os corpos JSON são **snake_case**. A documentação
interativa está no Swagger (`/swagger`).

**Antiforgery de verdade:** `GET /antiforgery/token` devolve o token
(cookie + token em memória no front) e cada escrita envia
`X-XSRF-TOKEN` com `credentials: include`. Nada de token fixo ou
desligado.

## Base URL da API — trocar sem rebuild

O front aponta para `localhost` por padrão, mas basta mudar a base URL:

1. na tela **Integração** do admin (salva no navegador, vale na hora); ou
2. em `frontend/public/config.json` (servido junto com o front — no Docker,
   o compose monta ele por cima do `dist/`; edite e reinicie o front); ou
3. em `VITE_API_BASE_URL` (só o padrão inicial da build, `.env`).

O mesmo vale para o Keycloak (`keycloakUrl` / `VITE_KEYCLOAK_URL`).
Ver `frontend/README.md`.

## Estrutura do repositório

```
backend/                 C# .NET 10 — solução SistemaAnuncios.slnx (só backend)
  src/MpIa.Domain/       Entidades + regras de domínio
  src/MpIa.Repository/   Dapper + RepositoryBase (tudo via procedures)
  src/MpIa.Service/      Serviços + DTOs + AutoMapper
  src/MpIa.Api/          Controllers REST + Program.cs + Dockerfile
frontend/                React + Vite — projeto apartado
  src/api/               Cliente REST tipado + tipos do protocolo
  src/lib/keycloak.ts    Login PKCE, refresh, logout, "esqueci a senha"
  public/config.json     Base URL da API + Keycloak em tempo de execução
database/                schema.sql, procedures.sql, seed.sql, README.md
keycloak/                Realm MP-IA (export + import nativo, tema mpia)
k8s/                     Manifests básicos para Kubernetes
docs/ARQUITETURA.md      O desenho completo (DDD, procedures, Keycloak, Redis, k8s)
HISTORICO.md             O histórico, etapa por etapa
```

## Banco — tudo via stored procedures (Dapper, sem EF Core)

Não há Entity Framework. Todo SQL de negócio vive em
`database/procedures.sql`:

- **FUNCTION** para consultas e operações que devolvem linhas (o Postgres
  não devolve result set de PROCEDURE sem refcursor, e o Dapper não
  consome refcursor): `sp_anuncios_listar`, `sp_anuncios_relatorio`,
  `sp_precos_analise`, `sp_lojas_listar`, …
- **PROCEDURE** para comandos, com `INOUT` quando devolvem valor
  (ex.: o id criado): `sp_anuncio_criar`, `sp_anuncio_atualizar`,
  `sp_liberacao_salvar`, …
- O C# só chama por nome (`SELECT * FROM sp_*` / `CALL sp_*`), nunca
  monta SQL. A base reutilizável é `RepositoryBase`
  (`QueryFunctionAsync`, `ExecuteProcedureAsync`, …).

## Redis — cache, pensando no Kubernetes

O cache da API é configurável (`Cache:Provider` = `Memory` ou `Redis`):

- **Memory** (padrão): cache em memória, sem dependência externa.
- **Redis** (no compose do app, `redis:6379`): configurações, lojas,
  banner e contagem de republicação (TTL 60 s), invalidados na escrita.
  Listas de anúncios **não** são cacheadas.

O Redis existe para o futuro com containers/Kubernetes: com o cache
fora do processo, a API vira stateless e pode escalar com réplicas.
Manifests básicos em `k8s/` (namespace, ConfigMap, Deployments/Services
da API, do front e do Redis, StatefulSet do Postgres, Deployment do
Keycloak e Ingress) — ponto de partida, não produção pronta.

## Documentação

- `docs/ARQUITETURA.md` — o desenho completo.
- `docs/seguranca-endpoints-publicos.md` — captcha Turnstile, rate
  limit por IP, cabeçalhos/CSP e regras de WAF da Cloudflare.
- `database/README.md` — schema, procedures e seed.
- `backend/README.md` — os projetos C#.
- `frontend/README.md` — o front apartado.
- `HISTORICO.md` — o histórico, etapa por etapa (a refatoração é a
  **etapa 32**).

## Sentry (erros e tracing)

Backend e frontend reportam para o Sentry (organizacao
`jordaopelissari`, projetos `farolml-backend` e `farolml-frontend`).

- Backend: DSN na secao `Sentry` do `appsettings.json`; troque ou
  desligue com a variavel de ambiente `Sentry__Dsn` (vazia desliga).
  No compose, `SENTRY_DSN_BACKEND`.
- Frontend: DSN no campo `sentryDsn` do `frontend/public/config.json`
  (tempo de execucao, sem rebuild) ou `VITE_SENTRY_DSN` no build.
- DSN nao e segredo de login; token de autenticacao nunca vai no
  codigo. Sem PII padrao; sample rate dev 1.0, producao 0.1.
- Teste manual: `GET http://localhost:5080/debug-sentry` (so
  Development) e, no console do navegador,
  `window.__farolmlSentryTest()`.
