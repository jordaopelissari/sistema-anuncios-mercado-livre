# Sistema de Anúncios Mercado Livre — TUDO JUNTO, numa solução só

Front React, backend C# (.NET 8), banco PostgreSQL e Keycloak **no mesmo
pacote e na mesma solução do Visual Studio**: é abrir o
**`SistemaAnuncios.sln`** e os três projetos aparecem lado a lado —
nada de ZIP separado para o front e outro para o backend.

Nos pacotes anteriores o front vinha com a pasta do backend **vazia**
(“adicionar aqui”) e o backend vinha **sem solução nenhuma**. Aqui o
backend de verdade (`MpIa.Api`) já está **dentro** da solução, o front já
aponta para ele (`frontend/.env` → `http://localhost:5080`) e a API já
traz `launchSettings.json` na porta 5080 — F5 sobe os dois juntos.

---

## Estrutura do pacote

```
SistemaAnuncios.sln            A SOLUÇÃO ÚNICA do Visual Studio 2022
SistemaAnuncios.slnLaunch      Perfis de inicialização conjunta (F5):
                               "Front + Backend C#" e "Front + Mock (Bun)"
frontend/                      O front React + TypeScript (Vite)
  SistemaAnuncios.Web.esproj     Projeto do front no VS (F5 = npm run dev)
  .env                           Já aponta para a API C# (localhost:5080)
  src/                           Telas por feature (ver mapa abaixo)
  server/                        O mock TypeScript (Bun) — alternativa,
    SistemaAnuncios.MockApi.esproj  mantido para comparar mock x real
  data/mock.json                 O salvamento do mock TS (só do mock)
backend/
  MpIa.Api/                      O backend C# (.NET 8, EF Core)
    MpIa.Api.csproj
    Properties/launchSettings.json  Porta 5080 (+ perfil SQLite local)
    Domain/  Data/  Actions/  Services/  Auth/  Common/
database/                      PostgreSQL: schema.sql + seed.sql
keycloak/realm-export/         O realm MP-IA pronto para importar
data/mock.json                 Estado atual — fonte do seed do banco
docker-compose.infra.yml       INFRA: postgres + keycloak (rede mpia-net)
docker-compose.app.yml         APP: api + front (usa a rede da infra)
docs/ARQUITETURA.md            Decisões e guia de manutenção
```

Pastas da solução no VS: **01 - Front (React)** · **02 - Backend C#
(.NET 8)** · **03 - Mock TypeScript (alternativa)** · **04 - Banco,
Keycloak e Docker** (os SQL, o realm e o compose como itens da solução).

---

## Rodar no Visual Studio 2022 (o caminho principal)

Pré-requisitos:

- **Visual Studio 2022 (17.11 ou mais novo** — é a versão que lê o
  arquivo `.slnLaunch` com os perfis de inicialização conjunta) com as
  cargas **“Desenvolvimento web e ASP.NET”** (traz o .NET 8 e entende o
  projeto C#) e **“Desenvolvimento do Node.js”** (entende os `.esproj`
  e roda o `npm install` sozinha ao abrir).
- **Node 20+** no PATH (a carga do Node.js já traz um).
- **Bun** — só se for usar o perfil do mock TypeScript.
- **Banco:** ou o PostgreSQL do compose da infra (suba só ele:
  `docker compose -f docker-compose.infra.yml up -d postgres`), ou
  nenhum — o perfil de
  inicialização **“MpIa.Api (SQLite local, sem Docker)”** roda a API
  com um arquivo local e importa o `mock.json` sozinho.

Passo a passo:

1. Abra o **`SistemaAnuncios.sln`**. Espere o VS restaurar tudo:
   NuGet do `MpIa.Api` e `npm install` dos dois projetos JavaScript.
2. Na barra de inicialização (ao lado do botão ▶), escolha o perfil
   **`Front + Backend C#`** — ele vem do `SistemaAnuncios.slnLaunch`
   e marca `SistemaAnuncios.Web` + `MpIa.Api` para iniciarem juntos.
   *(VS mais antigo que 17.11: botão direito na solução → “Configurar
   projetos de inicialização…” → “Vários projetos de inicialização” →
   os dois como “Iniciar”. É uma vez por máquina — o VS guarda no
   `.suo`.)*
3. **F5** (ou Ctrl+F5): sobem juntos —
   front em **http://localhost:5173** e API em
   **http://localhost:5080** (`GET /health` confirma; a documentação
   interativa da API fica em **http://localhost:5080/swagger**). Breakpoints
   funcionam nos dois lados: C# no VS e TypeScript pelo
   `frontend/.vscode/launch.json` (Chrome/Edge).
4. **Build da solução** compila a API (`dotnet build`) e chama
   `npm run build` no front e `npm run typecheck` no mock — os
   comandos são os dos `package.json`, sem duplicar nada nos projetos.

Para rodar um projeto só, botão direito nele → “Definir como projeto
de inicialização”. O perfil **`Front + Mock (Bun)`** troca a API C#
pelo mock TypeScript (porta 5057) — aí troque também o
`VITE_API_BASE_URL` no `frontend/.env` para `http://localhost:5057`.

### Acessos de teste — usuários completos

As senhas abaixo são as do **pacote de demonstração** (no banco ficam
só os hashes). Todo usuário comum entra direto na própria loja — não
há seletor de loja no login, porque cada username pertence a uma loja
só. O `admin` não tem loja: ele administra a plataforma.

| Usuário   | Senha   | Loja               | Papel na ferramenta |
|-----------|---------|--------------------|---------------------|
| `admin`   | `admin` | — (plataforma)     | Admin da plataforma: tela de Lojas, Integração, cadastro/reset do super usuário de cada loja |
| `otavio`  | `user`  | União Auto Peças   | **Super usuário** da União (o administrador das publicações da loja) |
| `jordao`  | `user`  | União Auto Peças   | Usuário comum, só visualização |
| `jose`    | `user`  | União Auto Peças   | Usuário comum, só visualização, sem e-mail cadastrado |
| `douglas` | `user`  | Istranhu Auto Peças| **Super usuário** da Istranhu |
| `joao`    | `user`  | Istranhu Auto Peças| Usuário comum, sem nenhuma liberação |

**As lojas do pacote**

| Loja | Super usuário | E-mail do super | Limite de fotos/anúncio (atual / teto do admin) | Índice IA | Anúncios |
|------|---------------|-----------------|--------------------------------------------------|-----------|----------|
| União Auto Peças (`uniao`) | `otavio` | otavio@asd.com | 4 / 4 | 0,65 | 300 (autopeças — 40 originais + 260 do catálogo ampliado `CAT-`, para testar a paginação) |
| Istranhu Auto Peças (`istranhu`) | `douglas` | douglas@istranhu.com | 50 / 50 | 0,65 | 40 (informática) |
| Veste Bem Modas (`vestuario`) | — nenhum — | — | 50 / 50 | 0,65 | 0 — loja vazia de propósito, para testar o cadastro do primeiro super usuário pelo admin |

**Liberações de cada usuário** (as **10 flags** por
usuário/loja, como estão hoje no `data/mock.json` / tabela
`liberacoes_usuario`; ✔ = liberado). **Ver os anúncios NÃO é
liberação**: todos os usuários de uma loja veem os anúncios (Painel,
funil, busca e descrições) — é o mínimo da ferramenta; as flags
abaixo são só de edição/ação — com uma exceção: **ver os
Relatórios é liberação** (`view_reports`), porque os relatórios
não fazem parte do mínimo (o botão Relatórios e a tela só aparecem
para quem a tem):

| Liberação | admin | otavio | jordao | jose | douglas | joao |
|-----------|:-----:|:------:|:------:|:----:|:-------:|:----:|
| Cadastrar anúncios (`create_ads`) | ✔* | ✔ | — | — | — | — |
| Publicar anúncios (`publish_ads`) | ✔* | ✔ | — | — | — | — |
| Mudar preços (`change_price`) | ✔* | ✔ | — | — | — | — |
| Editar identidade visual (`edit_identity`) | ✔* | ✔ | — | — | — | — |
| Editar banner (`edit_banner`) | ✔* | ✔ | — | — | ✔ | — |
| Editar margem/relatório (`edit_margin`) | ✔* | ✔ | — | — | — | — |
| Editar limite de fotos (`edit_photo_limit`) | ✔* | — | — | — | — | — |
| Editar índice da IA (`edit_ai_threshold`) | ✔* | ✔ | — | — | — | — |
| Validar preços (`validate_price`) | ✔* | — | — | — | — | — |
| Ver relatórios (`view_reports`) | ✔* | ✔ | — | — | ✔ | — |

\* O `admin` da plataforma não usa flags: ele tem acesso total às
telas de administração (Lojas e Integração). Quem manda nas
liberações **dentro** de uma loja é o super usuário dela — e ele só
libera para os outros o que ele mesmo tem (regra em cascata: tirar
uma função do super usuário tira a mesma função de todos os usuários
daquela loja).

E-mails cadastrados: `jordao@asd.com` (jordao), `otavio@asd.com`
(otavio), `douglas@istranhu.com` (douglas), `joao@istranhu.com`
(joao); o `jose` não tem e-mail. O e-mail do super usuário é
obrigatório no cadastro dele pelo admin.

**Regras do super usuário** (valem para otavio e douglas): ele é o
administrador **das publicações/da ferramenta** na loja, não da loja
em si — e o app avisa isso a ele. O admin da plataforma **não busca**
o super usuário: a tela da conta o mostra direto, e só há opção de
cadastrar quando a loja não tem nenhum (é o caso da Veste Bem). A
senha do super usuário é **gerada pelo backend** — não é digitada no
admin e **não vai por e-mail**: o app só mostra a senha gerada na
hora em que ela é gerada. Já havendo super usuário, não há novo
cadastro — só reset de senha. O nome dele não muda; o e-mail pode ser
corrigido. O super usuário não pode ser desativado — o que se
desativa é o **acesso dele à loja**. A tela mostra só as informações
do super usuário, sem lista de usuários.

No banco ficam só os **hashes** das senhas. Senha nova é **gerada pelo
backend** (3 caracteres no dev, `Senhas:ComprimentoGerada` no
`appsettings.json`), troca o hash na hora e é avisada **uma única vez**
na resposta — nada vai por e-mail.

---

## Rodar tudo no Docker (sem VS)

O compose é **dividido em 2 arquivos** — a infra sobe e para
separada do app:

```bash
# 1) Infra: banco + Keycloak (cria a rede mpia-net)
docker compose -f docker-compose.infra.yml up -d

# 2) App: API + front
docker compose -f docker-compose.app.yml up -d --build
```

Tudo de uma vez também funciona:
`docker compose -f docker-compose.infra.yml -f docker-compose.app.yml up -d --build`.

**Parar:** pare o **app antes da infra** — se parar a infra com o app
no ar, o Docker reclama que a rede/volume “ainda está em uso”:

```bash
docker compose -f docker-compose.app.yml down      # app primeiro
docker compose -f docker-compose.infra.yml down    # depois a infra
docker rm -f <container>                            # forçar um container
docker compose -f docker-compose.infra.yml down -v # + apaga os dados do banco
```

> No desenvolvimento no Visual Studio, **não** suba a API do Docker
> junto com a do VS — as duas usam a porta 5080. Para desenvolver no
> VS, suba só a infra: `docker compose -f docker-compose.infra.yml up -d`.

> **Se o build da API quebrar com `MSB4018` / `Unable to find fallback
> package folder 'C:\Program Files\Microsoft Visual
> Studio\Shared\NuGetPackages'`:** era o `obj/` gerado no Windows
> entrando no contexto do Docker. Já está corrigido
> (`.dockerignore` na API + `publish` com restore dentro do Linux).
> Para refazer do zero: `git pull` e
> `docker compose -f docker-compose.app.yml up -d --build --no-cache`.

> **Se o front mostrar o overlay vermelho `[plugin:vite:esbuild] The
> service is no longer running`:** era o servidor de desenvolvimento
> do Vite rodando no Docker — o serviço do esbuild morria dentro do
> container e restart/rebuild não resolviam. Já está corrigido: o
> front no Docker agora é build de produção servido pelo
> `vite preview` (não há mais esbuild em execução). Para aplicar,
> `git pull`, `docker compose -f docker-compose.app.yml down --rmi local`
> (apaga a imagem antiga do front) e
> `docker compose -f docker-compose.app.yml up -d --build --no-cache`.
> Lembrete: a base da API é embutida no build — para o IP da máquina,
> exporte `VITE_API_BASE_URL` antes do up (ex.:
> `$env:VITE_API_BASE_URL="http://192.168.0.15:5080"`).
>
> **Se o build de produção do front falhar no Docker com
> `[vite:esbuild] The service was stopped` no meio do `npm run build`
> (ex.: em `src/assets-base64/embreagem.ts`):** era falta de memória
> no build — as fotos em base64 eram milhares de literais `"..." +
> "..."` concatenados e o esbuild morria transformando a AST gigante
> (o build chegava a ~3 GB de pico). Já está corrigido: cada foto/logo
> agora é um único literal, e o pico caiu para menos de 1 GB. Para
> aplicar, `git pull`, `docker compose -f docker-compose.app.yml down
> --rmi local` e `docker compose -f docker-compose.app.yml up -d
> --build --no-cache`. Se persistir, aumente a memória do Docker
> Desktop em Settings > Resources > Memory para 4 GB ou mais.
>
> **Se o front abrir mas os anúncios não carregarem (API no ar, Swagger
> abrindo):** era o volume Postgres antigo, criado por uma versão anterior,
> sem a coluna `configuracoes.itens_por_pagina_precos` (o `seed.sql` só roda
> no primeiro up com o volume vazio). Já está corrigido: a API atualiza o
> schema sozinha na subida, sem apagar dados. Para aplicar: `git pull` e
> `docker compose -f docker-compose.app.yml up -d --build`. Os anúncios do
> volume antigo voltam (40 da União). Para completar a União até os 300,
> sem apagar nada: no Swagger, `POST /actions` com
> `{"action": "seedUniaoCatalog300", "args": {}}`. Alternativa — recriar
> do zero: `docker compose -f docker-compose.infra.yml down -v` (**apaga
> os dados do banco**, só dados de exemplo) e depois subir a infra e o app
> de novo, que o `seed.sql` recria os 340 anúncios.

| Serviço   | Endereço               | O que é                                  |
|-----------|------------------------|------------------------------------------|
| Front     | http://localhost:5173  | O painel (sobe junto, sem profile)       |
| API C#    | http://localhost:5080  | `POST /actions`, `GET /health`           |
| Swagger   | http://localhost:5080/swagger | Documentação/teste interativo da API |
| PostgreSQL| localhost:5432         | Banco `mpia` (schema + seed automáticos) |
| Keycloak  | http://localhost:8080  | Console admin/admin, realm **MP-IA**     |

A raiz da API (http://localhost:5080) redireciona para o Swagger. Nele,
o botão **Authorize** aceita o Bearer devolvido pela action `login`
(chame `POST /actions` com `{"action":"login","args":{...}}` direto na
página do Swagger para testar o protocolo inteiro sem o front).

## O que este pacote é — e o que foi feito nele (resumo detalhado)

Este é o MVP completo do painel de anúncios, com **tudo junto numa
solução só**. O histórico completo, etapa por etapa, está no
**`HISTORICO.md`** na raiz do pacote. O essencial:

- **Página pública + painel logado.** O app abre numa página pública
  que explica o MVP. O painel (lista de cards de anúncios, funil por
  etapa, busca) é a “lista de publicações” — **não existe** uma
  função separada de “publicações recentes”: a lista de cards É a
  lista, paginada no servidor (`listAds` com `offset` + `limit`; o
  front pede uma página por vez e nunca traz todos os elementos).
- **Cadastro em 6 etapas** (Fotos → Identificação por IA → Preço →
  Part number/OEM → Revisão → Publicado), com o campo inicial
  configurável: por fotos é o fluxo completo; por SKU ou código de
  barras é a consulta simples, sem análise de foto.
- **Análise de preços** simulando o backend: fila de correção com
  poucos itens por vez e a lista completa paginada; a correção
  simula a publicação no Mercado Livre, inclusive o retorno
  “não alterado na publicação”.
- **Identidade visual em HTML** único e editável (descrição no meio,
  via `{{descricao}}`), com aviso de divergência quando o modelo muda
  e a publicação não foi atualizada, e prévia “ver como ficou” no
  cadastro e em cada anúncio. Publicados desatualizados podem ser
  republicados em massa com a identidade nova — botão no cartão e no
  topo do Painel (com a contagem) e página própria da fila, um lote
  por página — sem liberação nova: tudo usa `edit_identity`, a
  mesma que muda a identidade.
- **Relatórios** de anúncios abertos, publicados, pausados,
  finalizados e finalizados vendidos, com margem do Mercado Pago
  configurável e ganho real — lista paginada (10/20/50, terceira
  configuração em “Paginações”), organizador estilo e-commerce
  (“Ordenar por”: Mais recentes, Menor preço, Maior preço, Nome A–Z,
  Nome Z–A) e exportação do relatório INTEIRO para PDF e Excel, na
  ordem escolhida. **Ver relatórios é uma liberação** (`view_reports`,
  a 10ª flag): o botão e a tela só aparecem para quem a tem — hoje os
  super usuários Otavio e Douglas.
- **Configurações** por loja e globais: banner (tema, logo, nome),
  aparência (branco/clean ou preto/dark), limites de fotos e índice
  da IA, campo inicial do cadastro, modelo HTML e as paginações.
- **Segurança:** nenhuma senha no cliente — login conferido no
  servidor contra hashes; o cliente guarda só papel + token de
  sessão. Arquivos (fotos e logos) **nunca são empurrados pelo
  front**: quem os serve é o backend, a partir do base64 guardado no
  banco (tabela `arquivos`), e o front só faz cache.
- **Mock × real:** o interruptor `isMockEnabled` fica no servidor.
  No mock, front e dados rodam sem banco (o mock TypeScript salva
  tudo num JSON em texto, imagens em base64 dentro dele). Fora do
  mock, **toda** chamada é validada no backend e leva Bearer token.
- **Docker em 2 partes:** `docker-compose.infra.yml` (banco +
  Keycloak) e `docker-compose.app.yml` (API + front) — ver a seção
  “Rodar tudo no Docker”.
- **Fotos em base64:** as fotos de exemplo e os logos padrão são
  texto base64 no front (`frontend/src/assets-base64/`), no
  `mock.json` e no banco — nenhum arquivo binário no pacote, para
  versionar tudo no Git. Detalhes na seção “Fotos” mais abaixo.

## O que mudou nesta versão (etapas 26, 27, 28, 29, 30 e 31 do HISTORICO)

- **O botão "Republicar identidade" agora pesquisa a contagem de
  verdade (etapa 31):** o número do botão não sai mais da lista em
  cache nem do total da fila — é uma pesquisa própria
  (`getRepublishCount`), refeita toda vez que a tela inicial é
  aberta. O valor é invalidado em tudo que pode mexer nele: salvar
  a identidade nas Configurações, republicar um lote e mover um
  anúncio para Publicado. A lista de anúncios também é invalidada
  ao salvar a identidade e buscada de novo ao entrar no Painel, então
  os selos dos cartões acompanham. Nenhuma coluna nova no banco.
- **Republicação em massa com a nova identidade (etapa 30):**
  publicados com a identidade desatualizada ganham o botão
  "Republicar com nova identidade" no cartão e o botão "Republicar
  identidade" no topo do Painel, com a contagem da fila — e uma
  página própria da fila, no padrão da Análise de preços (entra sem
  buscar; escolhe a ordenação e clica em "Buscar fila"). Cada página
  é um lote (10, 20 ou 50, quarta opção de "Paginações", só para
  quem tem a liberação de mudar a identidade): seleciona só a página
  na tela, republica só o lote, os republicados saem da fila e os
  próximos entram. Republicar carimba a versão atual e grava o
  registro — o cartão mostra "Republicado com a nova identidade em
  <data>". Sem liberação nova: tudo usa `edit_identity`.
- **Fim do piscar do topo no desktop (etapa 29):** trocar de
  página não deixa mais a vista subir sozinha e piscar o
  cabeçalho (União Auto Peças / Novo anúncio). A troca que deve
  ficar no lugar agora SEGURA o paginador clicado na posição
  exata da tela, desfazendo qualquer desvio do navegador, e as
  listas saíram da ancoragem de rolagem do navegador. O
  carregamento ganhou o tratamento desenhado pelo Jordao: popup
  preto “Aguarde…” na frente, esqueleto (caixas vazias animadas)
  embaixo e os paginadores mantidos — na abertura do app, na
  primeira carga do Painel e dos Relatórios e na consulta da
  Análise de preços. Regras de sempre: paginador de baixo só
  troca a página no lugar (inclusive o Anterior 2→1) e só o “1”
  sobe. Ressalva: o piscar nunca se reproduziu no navegador de
  teste — a correção foi por construção; a confirmação final é
  no aparelho do Jordao.
- **Rolagem da paginação refeita (etapa 26):** o mecanismo mede
  só o deslocamento visual atual da âncora e move o rolador dela
  exatamente esse tanto — se já estiver no lugar certo, não rola
  nada, só troca a página. Lugares certos: Painel = onde digita a
  busca; Relatórios = no “Ordenar por”; Análise de preços = no
  “Ordenar por”, que saiu de dentro da caixa e agora fica fora,
  acima da lista. O ajuste de página dos Relatórios só vale contra
  dados reais (enquanto a próxima página carrega, o clamp não
  reage).
- **Paginador de baixo não manda mais para cima (etapa 27):**
  Próxima, Anterior e números do paginador inferior só trocam a
  página e a vista fica no mesmo lugar, em qualquer página —
  inclusive da 10 em diante. A única exceção é o número “1”, que
  sobe até o lugar certo. O paginador de cima não mudou.
- **O “1” agora sobe de verdade + layout dos Relatórios
  (etapa 28):** o rolador real agora é detectado certo (o
  elemento de rolagem do documento quando ele é quem se move) e
  o pouso é confirmado com uma correção única pós-deslize, então
  o “1” chega ao lugar certo mesmo quando o deslize é combatido
  no caminho. Nos Relatórios, Exportar PDF/Excel fica no começo
  da página, antes do texto do relatório, e os dois filtros
  (Relatório à esquerda, Ordenar por à direita) ficam na mesma
  linha, onde o Ordenar estava.
- **Paginação sem travar nem piscar (etapa 25):** o Próximo do
  Painel não usa mais `scrollIntoView` — um único mecanismo move
  o rolador real da página até o topo da lista, e só rola se a
  vista estiver fora da posição (já no topo, só troca a página).
  Próximo sempre sobe de forma sutil; o Anterior de cima também
  pousa no topo da lista; o Anterior de baixo fica no mesmo lugar
  (inclusive voltando à página 1); o número “1” sobe de qualquer
  paginador. Nos Relatórios, o “vai ao 2 e volta ao 1” acabou: a
  consulta mantém a página anterior enquanto a próxima carrega.
  Limpeza: sem `scrollToAnchor`, sem rolagem duplicada na fila de
  correção e sem a prop/classe `flash` dos cards.
- **Paginação redesenhada** no Painel e na Análise de preços:
  controles em cima e embaixo da lista, números com a página 1, a
  última e 3 ao redor da atual (centrados), Anterior azul e Próxima
  amarela numa linha só — inclusive no celular. Cards entram com
  delay escalonado; sem piscar nem brilho ao pousar no topo.
- **União Auto Peças com 300 anúncios** de exemplo (SKUs `CAT-`) no
  `mock.json` e no `seed.sql`, para testar a paginação; a action
  nova `seedUniaoCatalog300` completa até 300 em bancos existentes.
- **Descrição do anúncio:** modal com ~80% da largura no desktop
  (Fechar menor e centralizado); no celular, sobreposição colada no
  topo (92vh) com a prévia do HTML renderizado mais alta (52dvh /
  384px). Ela é a exceção dos popups: abre no lugar, sem rolar.
- **Movimento no sistema todo:** transições de tela (avançar da
  direita, Voltar da esquerda com fade), botão “Voltar” nas páginas
  internas, hover de cor nos botões (branco e preto), loading ao
  recarregar que espera tudo carregar antes de revelar, âncoras com
  rolagem suave e seções com fade-up — tudo respeitando
  `prefers-reduced-motion`.
- **Análise de preços:** após analisar, a página mostra só o resumo
  e a tabela completa; a correção virou **tela sobreposta no topo**
  (botão “Corrigir preços fora da faixa (N)”) — a página rola ao
  topo **antes** de ela abrir. A mesma regra de dois tempos vale
  para todos os popups (exclusão, liberações): rola primeiro, abre
  depois — era a rolagem na janela errada que cortava o popup com a
  página para baixo.
- **Seção “Paginações”** nas Configurações: sempre visível para os
  cards (10/20/50); a de preços (5/10/15) só com liberação de preço;
  a de relatórios (10/20/50) só com a liberação “Ver relatórios”; e
  a da fila de republicação (10/20/50) só com a liberação “Mudar a
  identidade visual” — o tamanho é também o lote de cada
  republicação.
- **Relatórios paginados + exportação:** a lista de relatórios é
  paginada no servidor (`getReportAds`, com `offset`/`limit` e o
  total do relatório) e o PDF/Excel exporta o relatório INTEIRO, na
  ordem da tela — nunca só a página visível.
- **Ordenação estilo e-commerce:** o organizador “Ordenar por”
  (Mais recentes, Menor preço, Maior preço, Nome A–Z, Nome Z–A) é o
  mesmo seletor em todo lugar que tem lista — Painel, Análise de
  preços (e a fila de correção), Relatórios — com os filtros no
  mesmo combo box (etapa no Painel, tipo de relatório). A ordenação
  é aplicada no servidor, antes do corte da página (`listAds` aceita
  `sort`; `getReportAds` também).
- **Sem brilho no topo:** o brilho/piscar de chegada
  (`banner-arrive`/`list-arrive`) e o pulso de transparência dos
  cards foram removidos — ficou só a transição (rolagem suave e
  subida escalonada dos cards).
- **Tela sobreposta trava o fundo:** a descrição do anúncio e a
  fila de correção de preços travam a rolagem da página de trás
  (rolagem interna continua funcionando).
- **Alinhamento:** nos Relatórios, Exportar PDF/Excel fica no
  começo da página (antes do texto do relatório) e os dois
  filtros ficam na mesma linha (Relatório à esquerda, Ordenar à
  direita); descrição do relatório em uma linha, combo box com
  rótulo em linha própria e largura fixa ao texto, filtros do Painel
  na mesma linha (etapa à esquerda, ordenar à direita) no mobile e
  no desktop.
- **`view_ads` removido:** ver anúncios não é liberação — ficam só
  as 10 flags, no front, no mock, na API C#, no
  `mock.json` e no seed (no Postgres, a coluna `ver_anuncios` ficou
  LEGACY, com default).

> **Validação desta versão:** o front passou por `typecheck` e
> `vite build` aqui. O **backend C# não foi compilado neste
> ambiente (não há `dotnet` instalado)** — a confirmação do
> `dotnet build`/F5 a partir do clone é do Jordao, como nas etapas
> anteriores.

## Rodar no terminal (sem VS e sem Docker)

```bash
# API com SQLite local (importa o mock.json na primeira subida)
cd backend/MpIa.Api
dotnet run --launch-profile "MpIa.Api (SQLite local, sem Docker)"

# Front
cd frontend
npm install
npm run dev          # http://localhost:5173, já apontando para a 5080
```

Com PostgreSQL no lugar do SQLite: crie o banco `mpia`, rode
`database/schema.sql` + `database/seed.sql` (ou suba só o serviço
`postgres` do compose da infra) e use o perfil padrão `MpIa.Api` do
`dotnet run` — a connection string está no `appsettings.json`.

---

## Como o front conversa com o backend (um protocolo só)

```
POST {baseUrl}/actions   { "action": "listAds", "args": { ... } }
Authorization: Bearer <token do login>
X-XSRF-TOKEN: <antiforgery — token fixo ou desabilitado, tanto faz>
```

- **`VITE_API_BASE_URL`** (`frontend/.env`) é a única troca entre
  backends: `http://localhost:5080` = API C#, `http://localhost:5057`
  = mock TypeScript. O protocolo não muda — por isso o front é o
  mesmo nos dois modos.
- **Toda validação é no servidor** (formato, liberação, regra de
  negócio): o front é um ambiente inseguro e só exibe o que a API
  devolve. As 35 actions estão em `backend/MpIa.Api/Actions/` (uma
  classe por grupo, registradas em `Actions/Dispatcher.cs`) e, no
  mock, em `frontend/server/src/actions.ts`.
- **Arquivos nunca são empurrados pelo front:** o logo do banner sobe
  para o backend validar, fica no backend (tabela `arquivos`, base64)
  e é servido por ele; o front só faz cache na sessão.
- O interruptor **`isMockEnabled`** fica salvo no servidor (tela
  Integração do admin), nunca no front.
- **A lista de cards do painel é paginada no servidor.** Não existe
  função separada de “publicações recentes”: a lista de cards É a
  lista de publicações. O front chama `listAds` com `offset` +
  `limit` (e a etapa/busca, aplicadas no backend antes de fatiar) e
  recebe só os elementos da página — a primeira página é
  `offset 0, limit = itens por página`. Os tamanhos são QUATRO
  configurações separadas, editadas juntas em Configurações →
  **“Paginações”**: a dos cards (**10, 20 ou 50**, padrão 10, salva
  como `page_size`) — a seção é **sempre visível**, porque ver os
  anúncios é de todos —, a da Análise de preços (**5, 10 ou 15**,
  padrão 10, salva como `price_page_size`), que só aparece para
  quem tem liberação de preço (validar ou mudar preços), a dos
  Relatórios (**10, 20 ou 50**, padrão 10, salva como
  `report_page_size`), que só aparece para quem tem a liberação
  “Ver relatórios”, e a da fila de republicação (**10, 20 ou 50**,
  padrão 10, salva como `republish_page_size`), que só aparece para
  quem tem a liberação “Mudar a identidade visual” — e é também o
  lote de cada republicação em massa; sem liberação de preço, só a
  paginação dos cards aparece. A resposta traz ainda `counts` (contagens completas por
  etapa), `total` (total da loja) e `filtered_total` (total do
  filtro). A action `listPublications` foi removida, e a área de
  Publicações deixou de existir por completo: sem tela, sem bloco e
  sem liberação — “ver anúncios” não é liberação em nenhum lugar
  (as liberações por usuário são as **10 flags**).
- **A lista de Relatórios também é paginada no servidor**, pela
  action `getReportAds` (`storeId`, `report` — abertos, publicados,
  pausados, finalizados ou vendas — `offset`, `limit` até 1000 e o
  `sort` opcional), que devolve a página e o `total` do relatório.
  O PDF e o Excel exportam o relatório INTEIRO: o front chama
  `getReportAds` em páginas de 1000 até cobrir o total, na ordem
  que está na tela.
- **A fila de republicação também é paginada no servidor**, pela
  action `getRepublishQueue` (`storeId`, `offset`, `limit` até 1000
  e o `sort` opcional), que devolve só a página pedida e o `total`
  da fila (só os publicados/pausados com `template_outdated`). A
  action `republishAdsWithNewIdentity` (`storeId`, `ids` — 1 a 500)
  recarimba os selecionados com a identidade atual, grava
  `template_republished_at` em cada um e devolve por anúncio se
  republicou ou foi pulado, com `republished_count` e a
  `template_version` em vigor. As duas andam na liberação
  `edit_identity` — não há liberação nova.
- **Ordenação no servidor:** tanto `listAds` quanto `getReportAds`
  aceitam `sort` — `recentes` (padrão), `preco_crescente`,
  `preco_decrescente`, `nome_az` ou `nome_za` — aplicado antes do
  corte da página; anúncios sem preço ficam por último nas duas
  ordens por preço. No front, o mesmo seletor “Ordenar por” serve
  o Painel, a Análise de preços (e a fila de correção) e os
  Relatórios.

## Fotos — tudo em base64, e também no banco

Nenhuma foto é arquivo binário neste pacote: as 16 fotos de exemplo
dos anúncios e os 2 logos padrão das lojas vivem como **texto
base64** em três lugares consistentes entre si:

- **No front:** um módulo por foto em `frontend/src/assets-base64/`
  (`export default "data:<mime>;base64,..."`), montados no mapa
  `PHOTOS` de `frontend/src/lib/photos.ts` — por ser texto, tudo
  versiona no Git, sem binário.
- **No banco:** a tabela `arquivos` guarda o mesmo base64 nas chaves
  `fotos/<photo_key>` e `logos-padrao/<loja>`, semeadas pelo
  `database/seed.sql` e pelo `data/mock.json`
  (`imagens.fotos_exemplo` / `imagens.logos_padrao`). A API serve
  cada foto em **`GET /arquivos/fotos/<key>`**, com o mime da linha.
- **No mock TypeScript:** o base64 viaja dentro do próprio
  `mock.json` (`imagens.fotos_exemplo`) e é decodificado para os
  blobs em `/blobs/fotos/<key>` na importação do documento.

Os anúncios continuam guardando só o `photo_key` — a foto em si é
sempre resolvida a partir do base64.

## Banco de dados — PostgreSQL (pasta `database/`)

8 tabelas, multi-empresa por loja: `lojas`, `anuncios`, `credenciais`
(só hash), `liberacoes_usuario` (as 10 flags por usuário/loja; a coluna `ver_anuncios` ficou só como LEGACY, com default — nada lê nem escreve nela),
`configuracoes`, `catalogo_consulta`, `arquivos` e
`solicitacoes_credencial`. O `schema.sql` é gerado do modelo EF
(`dotnet run -- --schema-sql` em `backend/MpIa.Api`) e o `seed.sql`
do `data/mock.json` atual (3 lojas, 340 anúncios — 300 da União, usuários e
liberações). Detalhes em `database/README.md`.

> O **mock TypeScript** não usa banco nenhum: lê e grava direto no
> `frontend/data/mock.json` (imagens em base64 dentro do JSON). É só
> o modo alternativo — o sistema de verdade é API C# + PostgreSQL.

## Autenticação — Dev ou Keycloak (só configuração)

`backend/MpIa.Api/appsettings.json` → `Auth:Mode`:

- **`Dev`** (padrão): a action `login` confere a senha contra o hash
  no banco e emite o JWT da sessão.
- **`Keycloak`**: o Keycloak do realm **MP-IA** emite os tokens e a
  API só valida (`Auth:Keycloak:Authority`, audience `mpia-api`).
  O realm vai pronto em `keycloak/realm-export/MP-IA-realm.json`:
  clients `mpia-front` (público, PKCE) e `mpia-api`, papéis
  `admin`/`super_usuario`/`comum` e os usuários de teste.

## O que é mock dentro do backend (e onde trocar)

| Parte | Hoje | Para virar real |
|---|---|---|
| Publicação no Mercado Livre | `Services/` — mock que gera o MLB e simula o retorno “não alterado” | Implementar `IMercadoLivreService` com a API do ML |
| Comparáveis de preço | Mesmo mock (preço salvo ou +3%) | Idem |
| IA de catalogação | Mock que casa SKU/foto com a base de consulta (confiança 0,92; sem casamento 0,50 → segunda opinião) + `POST /api/ia/identificar` | Implementar `IIaCatalogacaoService` com um modelo de visão |
| Antiforgery | Token fixo em `GET /antiforgery/token` (vazio no appsettings = desabilitado) | Ligar o antiforgery do ASP.NET Core |

Integração/publicação no Mercado Livre e cálculo por rotas do
Mercado Pago **não** fazem parte deste pacote — estão mockados de
propósito, atrás das interfaces acima.

## Mapa do código

**Front — `frontend/src/`**: `main.tsx` e `App.tsx` (a casca do
painel), `api/client.ts` (cliente RPC tipado — os tipos nascem das
actions do servidor), `components/shared.tsx`, `lib/` (helpers,
sessão e os substitutos locais do SDK) e `features/` — uma pasta por
área: `anuncios`, `auth`, `cadastro`, `precos`,
`relatorios`, `configuracoes`, `admin`, `integracao`, `inicio`.
Um componente por arquivo; helper puro em `*-helpers.ts`, nunca
copiado entre telas.

**Backend — `backend/MpIa.Api/`**: `Program.cs` (rotas, auth, subida
e semeadura), `Domain/` (entidades), `Data/` (`AppDbContext` EF
Core + importação/exportação do `mock.json`), `Actions/` (o
protocolo, por grupo), `Services/` (hash de senha, JWT, mocks de ML
e de IA). EF Core foi escolhido no lugar de Dapper pelo volume de
CRUD multi-empresa — a decisão está em `docs/ARQUITETURA.md`.

**Mock TS — `frontend/server/src/`**: `index.ts` (HTTP),
`actions.ts` (as mesmas actions), `json-db.ts` (as “tabelas” em
memória sobre o JSON), `schema.ts`, `permissions.ts`, `mock-json.ts`,
`template.ts`, `space-sdk.ts`.

## Convenções (para quem for manter)

- Nada de regra de negócio só no front: quem valida é o servidor.
- Comando novo nasce no `package.json`/`launchSettings.json` —
  os projetos do VS (`.esproj`/`.csproj`) só chamam o que já existe,
  sem duplicar script.
- A solução e os projetos **são** versionados; `.vs/`, `*.suo` e
  `*.user` são de cada máquina e estão no `.gitignore`.
- Comentários explicam o *porquê* em cima de cada módulo; o código
  deve se ler sem eles.
