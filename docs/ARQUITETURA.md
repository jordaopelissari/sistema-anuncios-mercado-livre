# Arquitetura — guia rápido para quem for manter

## A ideia em uma frase

O front fala **um protocolo só** (`POST /actions` com Bearer + antiforgery)
e esta API implementa esse protocolo em C# com o estado no PostgreSQL.
Tudo que o mock TypeScript fazia em cima de um JSON, esta API faz em cima
do banco — as actions têm os mesmos nomes, argumentos e respostas.

## Onde fica cada coisa

- **Adicionar uma action:** handler numa classe de `Actions/` + uma linha
  em `Actions/Dispatcher.cs`. Valide os argumentos com `Args` e responda
  com `Saida` (os nomes de campo são snake_case porque é o que o front lê).
- **Mudar o banco:** mude a entidade em `Domain/`, rode a API (o EF cria em
  dev com `EnsureCreated`) e regenere `database/schema.sql` com
  `dotnet run -- --schema-sql`. Em produção séria, passe a usar migrations
  (`dotnet ef migrations add NomeDaMudanca`) no lugar do `EnsureCreated`.
- **Regra que se repete:** vai para `Services/` (ex.: conjuntos de
  liberações em `LiberacoesService`, hash em `SenhaService`). Actions não
  duplicam regra — elas orquestram.

## Decisões tomadas (e por quê)

1. **EF Core, não Dapper.** O modelo é relacional e cheio de CRUD por
   loja; o EF deixa o código pequeno e legível para quem está começando.
   As consultas são simples — não há query artesanal para manter.
2. **Um projeto só, pastas por responsabilidade.** Separar em vários
   projetos (Domain/Application/Infrastructure) é o passo seguinte quando
   o time crescer; hoje só adicionaria cerimônia.
3. **JWT próprio no modo Dev, Keycloak no modo Keycloak.** O esquema de
   autenticação escolhe o emissor pelo `iss` do token, então os dois
   modos convivem e a troca é configuração, não código.
4. **Hash de senha compatível com o mock** (SHA-256 de
   `painel-ml-mvp-v1:senha`) para ninguém trocar de senha na migração.
   É o ponto fraco conhecido: trocar por BCrypt/Argon2 é mexer só no
   `SenhaService` (e forçar a geração de senhas novas).
5. **Arquivos moram no banco** (tabela `arquivos`, base64) e só o backend
   os serve (`GET /arquivos/...`). O front nunca grava arquivo: ele manda
   o logo para a API validar (`uploadBannerLogo`) e recebe a URL de volta.
6. **ML e IA atrás de interfaces** (`IMercadoLivreService`,
   `IIaCatalogacaoService`). Os mocks são determinísticos de propósito:
   a mesma entrada dá a mesma saída, então a tela é testável.

## Fluxos que valem conhecer

- **Publicar** (`setAdStage` → `publicado`): carimba a versão/estado do
  template no anúncio e chama o serviço do ML; o retorno (inclusive a
  falha simulada) fica em `ml_sync_status`/`ml_sync_message`.
- **Identidade visual**: salvar o template sobe `template_versao` **só se
  mudou de verdade** (validação do backend); anúncios publicados com
  versão antiga voltam com `template_outdated: true` nas listagens.
- **Senha gerada**: `createUser`, `saveStoreManager`,
  `replaceStoreManager` e `resolveCredentialRequest` (aprovar) geram a
  senha, trocam o hash e devolvem o texto **uma vez** na resposta.
- **Cascata de liberações**: tirar uma função do super usuário da loja
  tira a mesma função de todos os usuários daquela loja.

7. **Compose em 2 arquivos.** `docker-compose.infra.yml` (postgres +
   keycloak + volume + a rede `mpia-net`) e `docker-compose.app.yml`
   (api + front, na rede externa da infra): a infra sobe/para sem
   derrubar o app e vice-versa — e parar o app antes da infra evita o
   erro de “recurso em uso” ao derrubar a rede. A ordem de subida é
   infra → app; não há `depends_on` entre arquivos de propósito.
8. **Fotos em base64, no código e no banco.** Binário não versiona
   bem (e nem todo canal de publicação aceita binário), então as
   fotos de exemplo e os logos padrão são texto base64: módulos em
   `frontend/src/assets-base64/`, seção `imagens` do `mock.json` e
   linhas da tabela `arquivos` no banco (servidas por
   `GET /arquivos/{key}`). Trocar uma foto é trocar o base64 nos três
   lugares — o script gerador está descrito em `HISTORICO.md`.

## Pendências conscientes

- Migrations do EF (hoje: `EnsureCreated` + scripts SQL versionados).
- Hash de senha com salt (BCrypt/Argon2) — ver decisão 4.
- Login do front direto no Keycloak (hoje o front usa a action `login`;
  no modo Keycloak, a API já valida os tokens dele).
- Cache de arquivos no front já existe (o cliente guarda a sessão e o
  antiforgery só em memória); o logo pode ganhar `Cache-Control` no
  endpoint `/arquivos` quando o volume importar.
