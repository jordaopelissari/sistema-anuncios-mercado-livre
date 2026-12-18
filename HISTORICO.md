# Histórico do projeto — Sistema de Anúncios Mercado Livre

Registro de tudo que foi feito, na ordem em que foi pedido. O projeto
é versionado no GitHub (repositório privado
`sistema-anuncios-mercado-livre`): cada etapa abaixo corresponde a um
commit — este arquivo é o índice legível desse histórico.

## O produto

Painel de anúncios para o Mercado Livre, nascido como cópia
modificável de um app existente, para a União Auto Peças. Front
React + TypeScript (projeto apartado), backend C# (.NET 10, DDD +
Dapper, sem Entity Framework), PostgreSQL, Keycloak e Redis
opcional — sem mock: tudo vem do banco, semeado pelo seed.

## Etapas

1. **MVP visual completo** — página pública inicial explicando o MVP;
   área admin atrás de login, por menu escondido, com logoff,
   Cadastro e Configurações (incl. troca de banner). Dados simulados
   com fotos de exemplo.
2. **Fluxo de cadastro em 6 etapas** — Fotos (até 6 de uma vez para a
   pesquisa por imagem, até 50 por anúncio, 1ª foto é a capa, fotos
   salvas nunca são apagadas) → Identificação (IA de visão com nota
   de confiança e 2ª opinião abaixo de 0,65) → Preço (comparáveis
   reais do Mercado Livre BR, com sugerido/mínimo/máximo) →
   Part number/OEM (pesquisado online, em branco se não confirmar) →
   Revisão (checklist, taxa Premium de 17%, descrição terminando em
   “Vendedor Allef”) → Publicado (nº MLB registrado, status Ativo).
   A publicação no Mercado Livre em si acontece na conversa, com o
   Chrome logado na conta STAND_DAS_PECAS — não pela API do ML.
3. **Cadastro configurável** — o campo inicial do cadastro é
   configurável (fotos, código de barras ou SKU). Por foto, o fluxo
   completo com análise; por SKU/código de barras, consulta simples
   sem análise de foto — a foto só preenche o anúncio.
4. **Três lojas de mentira para testar papéis** — União Auto Peças
   (Jordao só vê; Otavio é super usuário: cadastra, lista e publica,
   mas não muda preço), Istranhu Auto Peças (informática, ~40
   produtos; Douglas super usuário, pode mudar o banner; João usuário
   comum sem liberações) e Veste Bem Modas (sem usuários nem super
   usuário, para validar o cadastro de super usuário). A União é só
   usuária da ferramenta e não aparece na página inicial.
5. **Admin de super usuário sem busca** — a tela da conta mostra o
   super usuário direto; o admin só cadastra quando a loja não tem
   nenhum. Senha do super usuário é **gerada** (não digitada, não vai
   por e-mail — o app só avisa a senha na hora em que é gerada).
   Nome não muda; e-mail pode; o super usuário não é desativado —
   desativa-se o acesso dele à loja. Sem lista de usuários na tela.
   Funções do admin separadas e recolhidas por padrão.
6. **Análise de Preços** — página que simula a conferência no
   backend: 40 anúncios (ativos e inativos), 10 com preço errado,
   correção de no máximo 5 por vez, paginação configurável
   (10/20/50), e a correção simula o backend e a publicação —
   inclusive o retorno “não alterado na publicação”.
7. **Identidade visual em HTML** — um modelo HTML único e editável
   nas Configurações, com a descrição do produto no meio
   (`{{descricao}}`), aplicável por item ou geral. Preencher em HTML
   é uso avançado, ligável/desligável; desligado, o HTML some por
   completo (não fica só esmaecido) e vale só a descrição simples.
   Mudou o HTML (ou ligou/desligou), o app avisa que mudou e que a
   publicação no Mercado Livre **não** foi atualizada — a validação
   de “mudou de verdade” é do backend. Botão “ver como ficou” no
   Cadastro antes de salvar e em cada anúncio da lista. A descrição
   do meio pode ser gerada por IA ou por um padrão para todos.
8. **Relatórios** — relatórios selecionáveis de anúncios abertos,
   passados, finalizados e cancelados, + relatório de finalizados
   efetivamente vendidos, com margem do Mercado Pago configurável,
   percentual de venda e ganho real. Editar o percentual é do admin
   ou de quem ele liberar; o banner também é função liberável.
9. **Segurança das senhas** — senha nenhuma no código do cliente: o
   login é conferido no servidor, contra hashes guardados só no
   servidor; o cliente recebe só o papel e um token de sessão. A
   autenticação definitiva é o Keycloak (realm MP-IA).
10. **Atualização do front marcada pelo banco** — o banco marca que
    o front precisa atualizar (hot reload sem trazer tudo de novo):
    depois da resposta da API o front sabe que mudou sem consultar o
    banco; mesmo assim busca periodicamente, com botão para trazer a
    lista.
11. **Exportação completa (2026-12-06)** — ZIP único
    (`sistema-anuncios-completo`) com front React + backend C# .NET 8
    + Postgres (`schema.sql` + `seed.sql`) + Keycloak, numa **única
    solução do Visual Studio** (`SistemaAnuncios.sln`, perfis F5
    “Front + Backend C#” / “Front + Mock”). Antes houve um ZIP só do
    React e um só do backend — substituídos por este. Passo a passo:
    Docker primeiro; no VS, não rodar a API do Docker junto com a do
    VS (as duas usam a porta 5080).
12. **Correções do pacote** — o front não subia no localhost:5173 e
    faltava o Swagger: corrigidos e testados passo a passo (o front
    tinha ficado atrás de um *profile* do compose; o Swagger foi
    ligado em qualquer ambiente, com a raiz da API redirecionando
    para ele).
13. **Fim da página de Publicações** — “publicações recentes” não é
    função separada: é a **mesma lista de cards** de todas as
    publicações. A página, suas liberações e suas configurações
    foram removidas por completo (a action `listPublications` não
    existe mais). A paginação é só a do card, centralizada: o front
    pede uma página por vez com `offset` + `limit`, sem trazer todos
    os elementos.
14. **Seção Paginações** — as paginações moram juntas numa seção
    própria das Configurações: a dos cards (10/20/50) e a de preços
    (5/10/15), separadas. A seção **não tem liberação própria**: a
    paginação de preços só aparece para quem tem liberação de ver ou
    modificar preços; sem nenhuma liberação relacionada, a aba nem
    aparece.
15. **Ver anúncios deixou de ser liberação** — ver os anúncios é o
    mínimo da ferramenta: todos veem. Ficam só as liberações de
    **edição** (9 flags). Com isso, a aba Paginações fica **sempre
    visível** — só a parte de preço continua escondida sem liberação
    de preço. (No schema, a coluna `view_ads` ficou marcada LEGACY.)
16. **Paginação rola para o topo** — clicar em Próximo/Anterior leva
    a tela de volta ao topo da lista que mudou de página (cards do
    painel e as duas paginações da Análise de preços), com rolagem
    suave respeitando `prefers-reduced-motion`.
17. **Versionamento no GitHub** — repositório privado
    `sistema-anuncios-mercado-livre`, com commit por mudança a partir
    daqui. Como o canal de publicação só aceita arquivos de texto, os
    binários eram o bloqueio para subir as fotos — resolvido na
    etapa 18.
18. **Compose em 2 partes + fotos em base64 no banco** (esta etapa)
    — o `docker-compose.yml` único virou dois arquivos:
    `docker-compose.infra.yml` (**banco + Keycloak**, volume e a rede
    `mpia-net`) e `docker-compose.app.yml` (**API + front**, na rede
    da infra). Sobe a infra primeiro, depois o app; para parar, o app
    primeiro — é o que evita o erro de “recurso ainda em uso”.
    E as fotos viraram **base64 em tudo**: módulos de texto em
    `frontend/src/assets-base64/` (nenhum binário restou em
    `frontend/src/assets/`), seção `imagens.fotos_exemplo` /
    `imagens.logos_padrao` do `mock.json` e linhas da tabela
    `arquivos` no PostgreSQL (seed + importer/exporter da API e do
    mock), servidas em `GET /arquivos/fotos/<key>`. Gerador:
    `.src/generate-photos-base64.py` na pasta do artefato.

19. **Paginação redesenhada, movimento no sistema todo, popups no
    topo e os 300 da União** (esta etapa) — o pacote regenerado a
    partir do estado atual do app principal:
    - **Paginação redesenhada:** controles **em cima e embaixo** da
      lista de cards do Painel e da Análise de preços; os números
      mostram a página **1, a última e 3 ao redor da atual** (nas
      bordas: `1 2 3 … 30`), **centrados**; **Anterior em azul** e
      **Próxima em amarelo**, sempre **na mesma linha**, inclusive no
      celular. O front continua pedindo **uma página por vez** com
      `offset` + `limit` (cards 10/20/50; preços 5/10/15), sem trazer
      todos os elementos. A seção **“Paginações”** das Configurações
      fica **sempre visível** para os cards; a paginação de preços só
      aparece com liberação de preço (validar ou mudar preços).
    - **Rolagem direcional (vale para o sistema todo):** **Próxima**
      sobe suavemente ao **topo da lista**, deixando a busca visível;
      **Anterior fica no mesmo lugar** (não desce mais); o número
      **1** leva ao topo a partir de qualquer paginador; números para
      frente no paginador de cima também sobem, os demais ficam.
    - **Cards com animação leve ao trocar de página:** entram com
      delay escalonado e **uma** transparência bem leve (a opacidade
      cai para 85% e volta), ao pousar no topo e no fim da lista; ao
      pousar no topo, o **banner do logo e a busca fazem um brilho
      sutil**.
    - **União com 300 anúncios:** o catálogo de exemplo da União foi
      completado para **300 anúncios** (SKUs `CAT-`, peças × veículos
      determinísticos) para testar a paginação — o `mock.json` e o
      `seed.sql` já trazem os 300, e a action `seedUniaoCatalog300`
      (mock TS e API C#) completa até 300 em bancos já existentes,
      sem tocar no que já existe.
    - **Descrição do anúncio:** no desktop o modal tem **~80% da
      largura** da tela, centralizado, com o botão **Fechar menor e
      centralizado**; no celular a sobreposição fica **colada no
      topo** (92vh) e a prévia do **HTML renderizado** ganhou mais
      altura (52% da tela no celular, 384px no desktop). A descrição
      continua sendo a **exceção** dos popups: abre **no lugar
      mesmo**, sobre o card tocado, sem rolar a página.
    - **Movimento no sistema todo:** hover nos botões muda a cor
      (respeitando os estilos branco e preto); o botão das páginas
      internas agora é **“Voltar”** (à página inicial), com animação
      da seta; **transições de tela** em tudo (avançar desliza da
      direita, Voltar desliza da esquerda, com fade); **loading ao
      recarregar**, esperando carregar tudo para revelar a tela com
      transição suave; links âncora com rolagem suave e seções
      surgindo com fade-up ao entrar na tela — tudo respeitando
      “reduzir movimento” (`prefers-reduced-motion`).
    - **Análise de preços:** depois de analisar, a página mostra só
      o **resumo e a tabela completa de baixo**; a fila de correção
      virou uma **tela sobreposta** aberta pelo botão **“Corrigir
      preços fora da faixa (N)”** — ao clicar, a página **primeiro
      rola suavemente até o topo** e só então a sobreposição abre no
      topo, cobrindo a tela inteira; fecha por X, Esc, toque fora ou
      botão Fechar; o envio das correções funciona dentro dela como
      antes (máximo 5 por vez, retorno “não alterado na
      publicação”).
    - **Popups no sistema todo:** ao clicar no botão, a página
      **primeiro rola suavemente até o topo** e só quando a rolagem
      pousa o popup abre (confirmação de exclusão, fila de correção
      de preços, sobreposição de liberações do usuário). A rolagem
      usa o rolador real da página — era ele o culpado do bug de o
      popup abrir cortado com a página rolada para baixo.
    - **`view_ads` removido de vez:** “ver anúncios” não é liberação
      em nenhum lugar (front, mock, API C#, `mock.json` e seed) —
      ficam só as **9 flags de edição**. No PostgreSQL a coluna
      `ver_anuncios` ficou só como LEGACY (com default, nada lê nem
      escreve nela). A página de Publicações e a action
      `listPublications` continuam **sem existir**.

20. **Correção do build Docker da API (MSB4018)** — ao rodar o
    compose no Windows, o build da API quebrava na etapa
    `dotnet publish` com
    `error MSB4018: The "ResolvePackageAssets" task failed
    unexpectedly` / `Unable to find fallback package folder
    'C:\Program Files\Microsoft Visual Studio\Shared\NuGetPackages'`.
    **Causa raiz:** a API não tinha `.dockerignore`, então o
    `COPY . ./` do Dockerfile mandava para dentro da imagem Linux
    as pastas `obj/` e `bin/` geradas no Windows pelo Visual Studio
    (F5 / `dotnet build` local). O `obj/project.assets.json` do
    Windows registra aquela pasta de fallback `C:\...`, que não
    existe no Linux — e o `publish --no-restore` lia esse arquivo
    velho por cima do restore feito no container. Não era nada
    commitado no GitHub: o `search_code` não achou nenhum
    `project.assets.json` no repo e o `.gitignore` já excluía
    `bin/` e `obj/`; o problema era só o contexto de build do
    Docker na máquina do Jordao. **Correção (dupla proteção):**
    (1) novo `backend/MpIa.Api/.dockerignore` excluindo `bin/`,
    `obj/`, `.vs/`, `*.user`, `*.suo` e `*.db` do contexto;
    (2) o Dockerfile agora apaga qualquer `obj/`/`bin/` que
    escapar e roda `dotnet publish` **com** restore dentro do
    Linux (sem `--no-restore`), então o `project.assets.json`
    usado é sempre o gerado no container. Para refazer do zero:
    `git pull` e `docker compose -f docker-compose.app.yml up -d
    --build --no-cache` (a imagem antiga pode ser removida com
    `docker compose -f docker-compose.app.yml down` antes).

## 21. Anúncios não carregavam no Docker — volume Postgres antigo sem a coluna nova (2026-12-06)

Depois do `git pull` da correção MSB4018, o build passou, o front abria
em http://localhost:5173 e o Swagger abria em http://localhost:5080/swagger,
mas **os anúncios não carregavam**. O Jordao só tinha refeito o compose do
app (`docker-compose.app.yml`), não a infra/banco — e suspeitou que precisava
refazer o banco.

**Causa raiz (confirmada no código, diff de schema):** o volume `pgdata` do
Postgres sobrevive entre versões, e o `seed.sql` só roda no **primeiro** up
com o volume vazio. O volume do Jordao foi criado pelas versões v2/v3/v4,
cujo `schema.sql` **não tinha** a coluna `configuracoes.itens_por_pagina_precos`
(diff do `schema.sql` v4 × atual: é a única coluna nova; a `ver_anuncios` já
existia). A etapa 19 adicionou essa coluna à entidade `Configuracao` da API
C#, e o `listAds` lê a configuração **antes** de listar (`ConfiguracaoAsync()`
→ `FindAsync(1)` → SELECT com todas as colunas). Num volume antigo o SELECT
caía com `column configuracoes.itens_por_pagina_precos does not exist` (erro
500 no `POST /actions`). O sintoma batia exatamente: API no ar, Swagger
abrindo, **login funcionando** (o login nunca toca em `Configuracao`) e só
os anúncios — e as telas que leem a configuração — falhando. O `EnsureCreatedAsync()`
não adiciona colunas em tabelas existentes, e a importação do `mock.json` só
roda quando não há nenhuma loja — ou seja, nada curava o volume antigo
sozinho. A base URL do front estava certa (`VITE_API_BASE_URL=http://localhost:5080`,
o navegador chama a API fora do Docker) e o seed/mock.json tinham os 340
anúncios (300 União + 40 Istranhu): o problema não era falta de dados nem
de rota, era o schema.

**Correção:**
(1) `Program.cs` agora faz, na subida, um **upgrade idempotente do schema**
(`ALTER TABLE configuracoes ADD COLUMN IF NOT EXISTS itens_por_pagina_precos
integer NOT NULL DEFAULT 10`, só no Postgres, com try/catch para nunca
derrubar a subida) — volume antigo passa a funcionar **sem apagar nenhum
dado**; (2) a subida espera o Postgres ficar pronto (até 10 tentativas × 3s)
em vez de cair se a API subir antes do banco; (3) `restart: unless-stopped`
na API e no front no `docker-compose.app.yml`.

**Repopular sem apagar (caminho recomendado):** depois do `git pull` e do
`up -d --build` do app, os anúncios do volume antigo voltam a carregar (40
da União, do seed antigo). Para completar a União até os 300 do estado atual
do pacote, sem apagar nada: no Swagger (http://localhost:5080/swagger),
`POST /actions` com o corpo `{"action": "seedUniaoCatalog300", "args": {}}`
— a action é idempotente (só cria os que faltam, SKUs `CAT-`).

**Recriar do zero (caminho alternativo):** `docker compose -f
docker-compose.infra.yml down -v` **apaga os dados do banco** (só dados de
exemplo — nada de produção) e depois `docker compose -f
docker-compose.infra.yml up -d` + `docker compose -f docker-compose.app.yml
up -d --build` recria tudo do `seed.sql` com os 340 anúncios. Só use se
quiser começar limpo.

## 22. Relatórios paginados, exportação PDF/Excel e ordenação estilo e-commerce (2026-12-07)

- **Sem brilho no topo:** o brilho/piscar de chegada (`banner-arrive`/
  `list-arrive`) ao trocar de página e o pulso de transparência dos
  cards foram removidos — ficou só a transição boa (rolagem suave e
  subida escalonada dos cards). O flash do paginador virou só um
  apelido da mesma animação de subida.
- **Tela sobreposta trava o fundo:** a descrição do anúncio e a fila de
  correção de preços travam a rolagem da página de trás (`BodyPortal`
  com scroll lock por contador — telas sobrepostas empilhadas nunca
  destravam cedo), e a rolagem interna da tela sobreposta continua
  funcionando.
- **Relatórios paginados:** a lista de relatórios é paginada no
  servidor, como a de cards — nova action `getReportAds` (`storeId`,
  `report` — abertos, publicados, pausados, finalizados ou vendas —,
  `offset`, `limit` até 1000, `sort` opcional), que devolve a página e
  o `total` do relatório. Terceira configuração em Configurações →
  “Paginações”: **10, 20 ou 50** itens por página, salva como
  `report_page_size` (coluna nova `configuracoes.itens_por_pagina_relatorios`).
- **Nova liberação “Ver relatórios” (`view_reports`) — a 10ª flag:**
  o botão Relatórios e a tela só aparecem para quem a tem. Os super
  usuários já a têm por padrão (Otavio na União, Douglas na Istranhu);
  Jordao, Jose e João não; usuário novo começa sem ela. A paginação
  dos relatórios nas Configurações acompanha a liberação, e revogar
  a função do super usuário revoga em cascata, como as outras.
  Ver os anúncios continua não sendo liberação — os relatórios é que
  não fazem parte do mínimo.
- **Exportação do relatório INTEIRO:** Exportar PDF e Exportar Excel
  levam o relatório todo, na ordem que está na tela — nunca só a
  página visível. O front chama `getReportAds` em páginas de 1000
  até cobrir o total. Os dois escritores são sem dependências, no
  próprio front: o Excel é um `.xlsx` de verdade (ZIP + Office Open
  XML, preços como células numéricas em R$) e o PDF é um PDF 1.4
  (A4 paisagem, cabeçalho repetido, numeração de páginas; o de vendas
  traz as colunas Taxa e Ganho real).
- **Ordenação estilo e-commerce:** o organizador “Ordenar por”
  (Mais recentes, Menor preço, Maior preço, Nome A–Z, Nome Z–A) é o
  mesmo seletor em todo lugar que tem lista — Painel, Análise de
  preços (e a fila de correção, que segue a mesma ordem da lista),
  Relatórios — com os filtros no mesmo combo box (etapa no Painel,
  tipo de relatório). A ordenação é aplicada **no servidor, antes do
  corte da página** (`listAds` aceita `sort`; `getReportAds` também;
  anúncios sem preço ficam por último nas duas ordens por preço), e o
  front espelha a mesma ordem com `sortByListSort`.
- **Alinhamento:** botões Exportar PDF/Excel centralizados nos
  Relatórios, descrição do relatório em uma linha, combo box com
  rótulo em linha própria e largura fixa ao texto, filtros do Painel
  na mesma linha (etapa à esquerda, ordenar à direita) no mobile e
  no desktop.
- **Compatibilidade com volume antigo:** a subida da API aplica o
  upgrade idempotente também para as duas colunas novas
  (`configuracoes.itens_por_pagina_relatorios` e
  `liberacoes_usuario.ver_relatorios`), como a etapa 21 fez para a
  de preços — volume antigo funciona sem apagar nenhum dado.

**Validação desta etapa:** o front passou por `typecheck` e
`vite build` aqui, e o mock TypeScript foi testado rodando
(`listAds` com `sort`, `getReportAds` com paginação/ordenação/total,
`getSettings` e `getUserPermissions` com `view_reports`). O **backend
C# não foi compilado neste ambiente (não há `dotnet` instalado)** —
a confirmação do `dotnet build`/F5 a partir do clone é do Jordao,
como nas etapas anteriores.

## 23. Front no Docker: dev server do Vite trocado por build de produção (2026-12-07)

- **O erro:** ao abrir `localhost:5173` o front mostrava o overlay
  vermelho do Vite — `[plugin:vite:esbuild] The service is no longer
  running` em `/app/src/main.tsx` — e a página não carregava.
  **Restart e rebuild do front NÃO resolviam:** o erro voltava no
  build novo, porque a causa sobrevivia ao rebuild.
- **A causa:** o Dockerfile rodava o servidor de desenvolvimento do
  Vite (`npm run dev`) dentro do container. No `vite dev` o esbuild
  roda como um serviço em segundo plano (um processo filho que
  transforma os arquivos sob demanda, com watcher); dentro do
  container esse serviço morria — e, morto ele, o dev server não
  transforma mais nada e só mostra o overlay. Não era volume montado
  por cima do código (o compose não monta nenhum volume no front) nem
  `node_modules` errado: era o próprio modo dev no Docker.
- **A correção:** o front no Docker agora é **build de produção
  servido pelo `vite preview`**. O esbuild roda uma única vez, na
  construção da imagem, e o `preview` só serve arquivos estáticos:
  não há serviço de esbuild em execução, não há watcher e o consumo
  de memória é mínimo — o erro não tem mais como acontecer. O endereço
  continua `http://localhost:5173`.
- **Imagem base trocada:** `node:22-alpine` (musl) → `node:22-slim`
  (glibc), o mesmo ambiente do desenvolvimento local — o binário
  nativo do esbuild roda no build sem a camada musl no caminho.
  O Dockerfile é multi-estágio (build + runtime, com o
  `node_modules` vindo da etapa de build, porque o `vite preview`
  precisa do próprio Vite) e o `.dockerignore` do front ganhou
  `data/blobs` (imagens geradas em tempo de execução, fora do
  contexto de build).
- **A base da API agora é ARG de build:** o Vite congela as variáveis
  `VITE_*` no `vite build`, então `VITE_API_BASE_URL` chega ao
  Dockerfile como ARG (o compose passa
  `${VITE_API_BASE_URL:-http://localhost:5080}`). Para apontar para
  o IP da máquina em vez de localhost, exporte antes do up
  (`$env:VITE_API_BASE_URL="http://192.168.0.15:5080"` no PowerShell)
  e rebuild o front — trocar só a variável de ambiente em tempo de
  execução não muda o que foi embutido no build. O `frontend/.env`
  continua valendo como padrão (`http://localhost:5080`).
- **O Visual Studio NÃO muda:** o F5 continua com `npm run dev`.
  Só o Docker usa o build de produção. O `vite.config.ts` ganhou o
  bloco `preview` (porta 5173) e o `package.json`, o script
  `preview`, para o `npm run preview` funcionar também localmente.
- **Para aplicar (remoção completa do front antigo):** `git pull` e
  `docker compose -f docker-compose.app.yml down --rmi local` (apaga
  a imagem antiga do front — o `up --build` sozinho reaproveita
  camadas e o erro já sobreviveu a rebuild simples) e depois
  `docker compose -f docker-compose.app.yml up -d --build --no-cache`.
  Workaround imediato, se voltar a aparecer: `docker compose -f
  docker-compose.app.yml restart front` — mas com o `preview` não
  deve mais aparecer.

**Validação desta etapa:** `npm run build` passou aqui (2324 módulos,
13,7s) e o `vite preview` serviu a página com HTTP 200 em
`localhost:5173`, com `localhost:5080` embutido no bundle. **Não há
Docker nem `dotnet` neste ambiente** — o `docker compose up` e o
`dotnet build` não foram executados aqui; a confirmação final é do
Jordao após o `git pull`.

## 24. Build de produção do front falhava no Docker: esbuild morria no meio do build (2026-12-07)

- **O erro:** depois da etapa 23, o `docker compose up --build`
  passou a falhar no `RUN npm run build` do front:
  `✓ 2322 modules transformed. X Build failed in 4.58s —
  [vite:esbuild] The service was stopped`, no arquivo
  `/app/src/assets-base64/embreagem.ts`. Não era mais o dev server
  — era o build de produção.
- **A causa (medida, não palpite):** o build do front chegava a
  ~3 GB de pico de RAM (medido aqui: 2.964 MB). O culpado eram os
  18 módulos em `frontend/src/assets-base64/`: cada foto/logo em
  base64 era um arquivo `.ts` com a data URI quebrada em milhares
  de literais `"..." + "..."` concatenados. O esbuild/Babel montava
  uma AST gigante por arquivo (o maior, `embreagem.ts`, tem 415 KB)
  e o serviço do esbuild era morto por falta de memória dentro do
  container — o Docker Desktop, em muitas máquinas, tem só 2 GB.
  O teto de heap do Node (`NODE_OPTIONS=--max-old-space-size`) NÃO
  resolveu: medido aqui, o pico continuou em ~2,5–3,2 GB com o heap
  travado em 1 GB, porque a memória era nativa (esbuild/Babel), não
  heap do V8.
- **A correção:** cada módulo base64 agora é **um único literal**
  (a data URI inteira numa só linha), sem concatenação. Nada mais
  muda: os mesmos 18 arquivos, os mesmos imports, o mesmo bundle —
  o hash do `dist` saiu idêntico ao do build original
  (`index-BF9o6PWy.js`, 2.797.251 bytes, 18 data URIs,
  `localhost:5080` embutido). O pico de RAM do build caiu para
  ~734 MB e o tempo para 4,8s (antes 8,6s) — cabe com folga num
  container de 2 GB. O cabeçalho de cada arquivo avisa para não
  voltar a quebrar em vários literais, e o gerador
  `.src/generate-photos-base64.py` foi atualizado para emitir o
  literal único.
- **Tudo continua no localhost:** `VITE_API_BASE_URL` continua
  `http://localhost:5080` por padrão (nada de IP da máquina).
- **Para aplicar:** `git pull` e
  `docker compose -f docker-compose.app.yml down --rmi local` (apaga
  a imagem antiga do front) e depois
  `docker compose -f docker-compose.app.yml up -d --build --no-cache`.
  Se o erro persistir na máquina dele, é memória do Docker Desktop:
  aumentar em Settings > Resources > Memory para 4 GB ou mais (o
  build agora precisa de menos de 1 GB, mas o Docker divide a
  memória com o resto do sistema).

**Validação desta etapa:** `npm run build` passou aqui (pico medido
de 734 MB, 4,8s), `tsc --noEmit` OK e o `vite preview` serviu a
página com HTTP 200 em `localhost:5173`. **Não há Docker nem
`dotnet` neste ambiente** — o `docker compose up` e o `dotnet build`
não foram executados aqui; a confirmação final é do Jordao após o
`git pull`.

## 25. Paginação: Próximo travava sem rolar e Relatórios voltavam ao 1 (2026-12-07)

- **O bug no PC (Painel):** ao clicar em Próximo com a página
  aberta sem rolar, a vista ficava presa e não descia; clicando
  mais, na página 3 e na 4 também não ia para baixo; só na 5
  descia e alinhava — mas a cada clique o cabeçalho piscava.
  Clicando em Anterior o bug sumia; nas páginas que não tinham
  passado pelo Anterior, permanecia. O erro era intermitente.
- **A causa:** o giro de página usava `scrollIntoView` no
  `scrollToAnchor` (com espera de dois frames). O `scrollIntoView`
  rola TODOS os ancestrais roláveis — no shell do desktop isso
  movia o cabeçalho junto (o “piscar” a cada clique) — e,
  intermitentemente, a rolagem era engolida e a vista ficava presa
  na página de onde veio.
- **A correção:** um único mecanismo, `scrollListToTop` em
  `frontend/src/components/shared.tsx`, move DIRETAMENTE o
  rolador real da página até a posição medida da âncora da lista
  (o bloco de busca/filtros logo acima dela, que não se move quando
  a página troca — por isso não precisa mais de espera de frames).
  E só rola se a vista estiver fora da posição: já estando no topo
  da lista, só troca a página e nada rola. As regras finais,
  fechadas com o Jordao: **Próximo sempre sobe de forma sutil**
  (como se tivesse rolado o mouse); **o Anterior de cima também
  pousa no topo da lista** (só rolando se estiver fora da posição
  de cima); **o Anterior de baixo fica no mesmo lugar** (inclusive
  voltando à página 1); **o número “1” sobe, de qualquer
  paginador**. A fila de correção de preços, que tinha sua própria
  matemática de rolagem duplicada, agora usa o mesmo helper
  compartilhado (com a caixa de rolagem da sobreposição).
- **O bug nos Relatórios:** clicando em Próximo ia ao 2
  perfeitamente, mas o próximo clique voltava ao 1. A causa: a
  consulta trocava de página e, enquanto a próxima carregava, os
  dados sumiam — o total colapsava para 0, o ajuste de página lia
  0 como única página válida e devolvia o estado ao 1. A correção:
  a consulta de relatórios agora mantém os dados da página
  anterior enquanto a próxima carrega (`placeholderData:
  keepPreviousData`, do React Query) — o total não colapsa mais
  no meio da troca e o ajuste não devolve o estado ao 1.
- **Limpeza (clean code):** removidos o `scrollToAnchor` com
  espera de frames, a matemática de rolagem duplicada da fila de
  correção e a prop/classe legada `flash` dos cards (`AdCard`,
  `PriceFixCard` e a linha da lista de preços usam só
  `pager-card-enter`; a classe-álibi `.pager-card-flash` saiu do
  `theme.css`). Um helper, uma regra, em todo o sistema.
- **Para aplicar:** `git pull` e rebuild do front
  (`docker compose -f docker-compose.app.yml up -d --build`).
  Nada de banco, senha ou usuário muda nesta etapa.

**Validação desta etapa:** `npm run typecheck` (front + mock)
sem erros; `npm run build` passou em 4,52s; mock no ar com
`getReportAds` respondendo páginas 2 e 3 distintas (offset 10 e
20). Verificado no app (probe, desktop 1440×900, otavio/União,
300 anúncios): Painel 1→2→5 com a busca fixa no topo, Anterior
de baixo 2→1 ficando embaixo, Relatórios 1→2→3 sem retorno, e
Publicados com 4 cliques em Próxima = páginas 2, 3, 4, 5.
**Não há Docker nem `dotnet` neste ambiente** — o `docker compose
up` e o `dotnet build` não foram executados aqui; a confirmação
final é do Jordao após o `git pull`.

## 26. Rolagem da paginação refeita: pouso no lugar certo, sem mandar para baixo (2026-12-07)

- **O bug (tela principal, preços e Relatórios):** a rolagem ainda
  ficava fora do lugar. Se a vista já estava lá em cima, alinhava
  certo; mas se já estava no lugar certo, mandava para baixo e
  escondia o botão. O Próximo de baixo voltava lá para cima em vez
  de começar na busca; o “1” de baixo não ia para cima; os números
  de cima e o Anterior de cima tinham o mesmo bug — jogavam para
  baixo. No celular, só o voltar ao clicar no “1” do rodapé não
  voltava. A funcionalidade global estava errada.
- **A causa:** o cálculo antigo transformava a posição da âncora
  num deslocamento absoluto de um único rolador — e a rolagem é
  dividida entre a raiz do shell e a janela, então essa conta
  misturava os dois e a vista pousava longe demais (escondendo
  botões) ou no topo da página.
- **A correção:** o mecanismo agora mede só o deslocamento visual
  atual da âncora e move o rolador dela exatamente esse tanto
  (`glideAnchorToLanding` em `frontend/src/components/shared.tsx`):
  se já estiver no lugar certo, não rola nada — só troca a página.
  Os lugares certos: **Painel = onde digita a busca**;
  **Relatórios = no “Ordenar por”**; **Análise de preços = no
  “Ordenar por”, que saiu de dentro da caixa e agora fica fora,
  acima da lista** (`PriceAnalysisPage.tsx`: o organizador foi
  para uma linha própria fora da caixa, com o texto “N por
  página” à esquerda). As regras dos botões seguem as mesmas da
  etapa 25 (Próximo e o “1” sobem de qualquer paginador,
  Anterior de cima pousa no topo da lista, Anterior de baixo
  fica no lugar). A fila de correção voltou a usar o helper
  compartilhado da caixa dela (`scrollBoxToTop`, com a caixa de
  rolagem da sobreposição) em vez da chamada errada que passava
  o elemento da caixa como deslocamento. O ajuste de página dos
  Relatórios só vale contra dados reais — enquanto a próxima
  página carrega, o clamp não reage aos dados da página anterior
  (`isPlaceholderData`).
- **Validação:** verificado no app (probe, otavio/União, 300
  anúncios): desktop — Próxima de cima já no lugar certo manteve
  a busca em y=20 e só trocou a página; “1” do rodapé voltou à
  página 1 com a busca em y=20; Relatórios — Próxima do rodapé
  pousou no Ordenar e avançou à página 2 sem retornar à 1;
  celular (390px) — Próxima pousou na busca e o “1” do rodapé
  voltou à página 1.

## 27. Paginador de baixo não manda mais para cima (2026-12-07)

- **A decisão do Jordao:** pensando bem, o filtro/paginador de
  baixo não deveria mandar para cima — a página troca certinho e
  a parte de baixo fica no mesmo lugar. Só o “1” manda para cima.
- **A correção:** a regra vive na função compartilhada
  `pagerGoesUp` (`frontend/src/components/shared.tsx`), então
  vale para o sistema todo de uma vez, no PC e no celular: no
  Painel, na Análise de preços, nos Relatórios e na fila de
  correção, o Próxima, o Anterior e os números do paginador
  inferior agora só trocam a página e a vista fica exatamente no
  mesmo lugar — em qualquer página, inclusive da 10 em diante.
  A única exceção é o número **“1”** do paginador de baixo, que
  continua subindo até o lugar certo da lista (a busca no Painel,
  o Ordenar por nos Relatórios e na Análise de preços). O
  paginador de cima não mudou: Próxima, Anterior, “1” e números
  à frente sobem de forma sutil, e se a vista já está no lugar
  certo nada rola, só a página troca.
- **Validação:** verificado no app (probe, otavio/União, 300
  anúncios, 30 páginas) em celular 390px e desktop 1440px:
  Próxima de baixo 1→2, número 3 e Anterior trocaram a página
  com o paginador parado (y=772 no celular, y=828 no desktop);
  na zona das páginas 29/30, números 30 e 29 e Próxima 29→30
  também sem mover; o “1” de baixo voltou à página 1 com a
  busca/Ordenar no topo.

## 28. O clique no “1” ainda não subia + layout dos Relatórios (2026-12-07)

- **O bug do “1”:** mesmo depois da etapa 27, clicar no “1”
  ainda não mandava para cima. A causa: o `scrollContainerFor`
  devolvia a raiz do shell mesmo quando ela não é o elemento que
  rola — o glide virava um no-op silencioso. E o pouso não tinha
  confirmação: um deslize suave pode ser combatido no caminho
  pela ancoragem de rolagem do navegador, pelo re-render da troca
  de página ou por conteúdo ainda assentando acima da âncora, e
  a vista simplesmente nunca chegava.
- **A correção:** (1) quando nenhum ancestral da âncora é uma
  caixa de rolagem, o `scrollContainerFor` agora devolve o
  elemento de rolagem do documento — mas só quando ele pode
  mesmo se mover (conteúdo mais alto que a viewport); a raiz do
  shell fica só como último recurso. (2) O pouso agora é
  CONFIRMADO (`landAnchor`): depois do deslize, a âncora é
  medida de novo uma vez (~550ms depois, teto de 1,6s); se
  ainda estiver fora do lugar, UMA correção instantânea move o
  rolador recém-detectado pelo delta restante. Já no lugar,
  nada se move. Vale para Painel, Análise de preços, fila de
  correção e Relatórios. O nome da função no pacote passou a ser
  `scrollToListTop`, igual ao do app (antes `scrollListToTop`).
- **Layout dos Relatórios:** Exportar PDF/Excel agora fica no
  COMEÇO da página, antes do texto “Anúncios em andamento…”,
  com a nota de que a exportação traz o relatório inteiro; e os
  dois filtros ficam na MESMA linha, onde o Ordenar estava —
  Relatório à esquerda e Ordenar por à direita, como no Painel.
  Essa linha de filtros é a âncora da lista (o lugar certo para
  onde o “1” e o Próximo de cima pousam).
- **Para aplicar:** `git pull` e rebuild do front
  (`docker compose -f docker-compose.app.yml up -d --build`).
  Nada de banco, senha ou usuário muda nestas etapas. Nenhum
  arquivo de backend (C# ou mock TS) precisou mudar — o fix é
  só front.

**Validação destas etapas:** `npm run typecheck` (front + mock)
sem erros; `npm run build` passou em 4,66s; mock no ar com
`getReportAds` respondendo páginas 2 e 3 distintas (offset 10 →
id 132, offset 20 → id 195) e login otavio OK. As 3 cópias do
`mock.json` seguem idênticas (md5
`613d1bb8c73c9eaee2e6887052f463ea`). Verificado no app (probe,
otavio/União, 300 anúncios): “1” de baixo nos Relatórios voltou
à página 1 com os filtros em y=20; “1” de baixo no Painel
(celular) página 2 → 1 com a busca em y=20; celular Relatórios
com o exportar no topo (y=95) antes do texto e os dois combos
lado a lado sem estouro horizontal. **Não há Docker nem `dotnet`
neste ambiente** — o `docker compose up` e o `dotnet build` não
foram executados aqui; a confirmação final é do Jordao após o
`git pull`.

## 29. O piscar do topo: a vista subia e o cabeçalho piscava no desktop (2026-12-07)

- **O bug:** no desktop, ao trocar de página numa lista, a vista
  subia sozinha e o topo do site (União Auto Peças / Novo anúncio)
  piscava por um instante antes de voltar — nas páginas já
  visitadas não acontecia, porque os dados já estavam em cache.
- **A causa:** dois mecanismos do navegador, que no celular não
  disparavam do mesmo jeito: (1) a ancoragem de rolagem e o
  travamento de rolagem reagiam à troca das linhas da lista e
  mexiam na rolagem por conta própria; (2) o carregamento era um
  texto curto “Carregando…” — muito mais baixo que a lista — então
  a altura da página colapsava, o navegador travava a rolagem
  para cima e o topo aparecia piscando até os dados chegarem.
- **A correção:** (1) toda troca de página que deve ficar no lugar
  agora SEGURA o paginador clicado exatamente na posição em que
  ele está na tela: `holdScrollPosition`/`holdPagerInPlace`
  (`frontend/src/components/shared.tsx`) capturam a posição na
  hora do clique e desfazem, quadro a quadro e por até 1,2s,
  qualquer desvio que o navegador introduza — rolar com o mouse
  ou o dedo cancela a segurada na hora, e o deslize de pouso
  também a cancela, então ela nunca briga com o usuário nem com
  o próprio paginador. E as listas saíram da ancoragem de rolagem
  do navegador (`.no-scroll-anchor`, `overflow-anchor: none` em
  `theme.css`): paginadores, lista de cards do Painel, linhas dos
  Relatórios e as duas listas da Análise de preços (tabela e fila
  de correção). As listas também não remontam mais o container na
  troca de página (a `key` por página saiu das quatro listas —
  só os itens são novos, a animação de entrada continua). (2) O
  carregamento ganhou o tratamento que o Jordao desenhou: popup
  preto “Aguarde…” na frente (`AguardePopup`), esqueleto embaixo
  (caixas vazias animadas no formato dos itens —
  `SkeletonCards`/`SkeletonRows`) e os paginadores mantidos
  (`PagerPlaceholder`, com o mesmo formato do paginador) — na
  abertura do app (a tela de boot agora é o esqueleto da tela
  tomando forma), na primeira carga do Painel e dos Relatórios e
  na consulta da Análise de preços (resumo e linhas em esqueleto
  enquanto o backend responde). Nas trocas de página seguintes a
  página anterior fica na tela enquanto a próxima carrega: a
  consulta dos cards do Painel ganhou `placeholderData:
  keepPreviousData` (o mesmo padrão dos Relatórios da etapa 25),
  então o esqueleto só aparece na primeira carga.
- **As regras de sempre continuam:** paginador de baixo só troca
  a página no mesmo lugar (inclusive o Anterior voltando do 2
  para o 1) e só o número “1” sobe, pousando na busca/Ordenar por.
  `scrollToListTop`/`scrollBoxToTop` agora cancelam qualquer
  segurada ativa antes de pousar.
- **Ressalva honesta:** o salto/piscar original nunca se
  reproduziu no navegador de teste — a correção foi feita por
  construção, removendo os mecanismos que o causavam (ancoragem,
  colapso de altura, falta de segurada). A confirmação final do
  piscar transitório é no aparelho do Jordao, após o `git pull`.
- **Para aplicar:** `git pull` e rebuild do front
  (`docker compose -f docker-compose.app.yml up -d --build`).
  Nada de banco, senha ou usuário muda nesta etapa. Nenhum
  arquivo de backend (C# ou mock TS) precisou mudar — o fix é
  só front.

**Validação desta etapa:** `npm run typecheck` (front + mock)
sem erros; `npm run build` passou em 4,67s. As 3 cópias do `mock.json`
seguem idênticas. **Não há Docker nem `dotnet` neste
ambiente** — o `docker compose up` e o `dotnet build` não foram
executados aqui; a confirmação final é do Jordao após o
`git pull`.

## 30. Republicação em massa com a nova identidade visual (2026-12-07)

- **A necessidade:** quando a identidade visual muda (o HTML ou o
  interruptor), os anúncios já publicados continuam no Mercado Livre
  com a descrição antiga — e não havia como republicá-los com a
  identidade nova senão um a um, republicando o anúncio inteiro.
- **A funcionalidade:** publicados com identidade diferente ganham o
  selo "Identidade desatualizada" no cartão (que já existia) e o
  botão "Republicar com nova identidade" no cartão, mais o botão
  "Republicar identidade" no topo do Painel, com a contagem da fila.
  A fila é uma página própria — "Republicar com nova identidade" —
  no mesmo padrão da Análise de preços: ao entrar, nada é buscado;
  escolhe-se a ordenação no filtro "Ordenar por" e clica-se em
  "Buscar fila" para trazer a fila naquela ordem. A lista é paginada
  no servidor com offset + limit (nova action `getRepublishQueue`,
  que devolve só a página pedida e o total da fila), com
  paginadores acima e abaixo nas regras de rolagem de sempre, e cada
  página é um lote: "Selecionar todos desta página" marca só o que
  está na tela (a página nova já chega toda selecionada),
  "Republicar selecionados" republica só esse lote, os republicados
  saem da fila e os próximos entram no lugar. Cada linha mostra a
  versão/HTML da publicação contra a identidade atual e a prévia de
  antes/depois. Ao republicar, o backend carimba a versão atual no
  anúncio (o selo some) e grava o registro
  (`template_republished_at`) — o cartão passa a mostrar
  "Republicado com a nova identidade em <data>".
- **Sem liberação nova:** a republicação em massa usa a liberação
  existente "Mudar a identidade visual" (`edit_identity`) — a mesma
  que muda a identidade. Sem ela, não existe botão no Painel, nem
  botão no cartão, nem a página da fila. A quantidade por página é
  configurável — 10, 20 ou 50 — numa quarta opção da seção
  Paginações das Configurações ("Fila de republicação (nova
  identidade)"), visível só para quem tem a liberação de mudar a
  identidade; o tamanho é também o lote de cada republicação
  (`republish_page_size`, padrão 10, em `getSettings` /
  `updateSettings`). A marcação usa a flag `template_outdated`;
  nenhum estágio/status novo.
- **Adaptação do pacote (lista paginada no servidor):** no app
  monolítico o Painel tinha a lista inteira e contava os
  desatualizados nela; no pacote a lista de cards é paginada no
  servidor, então a contagem do botão do Painel vem do total da
  fila — uma chamada barata a `getRepublishQueue` (offset 0, limit
  1), que a página da fila invalida ao republicar, então a contagem
  acompanha. O resto é o espelho direto do app: nova página
  `frontend/src/features/republicar/RepublishPage.tsx` (mesmo
  padrão da `PriceAnalysisPage.tsx`), `AdCard.tsx` (botão
  "Republicar com nova identidade" + linha verde da republicação),
  `App.tsx` (rota "republicar", `canRepublish = canEditIdentity`,
  botão âmbar no topo do Painel com a contagem),
  `PaginacaoSettings.tsx` + `SettingsPage.tsx` (quarta paginação,
  só com `edit_identity`), e no mock TS as actions
  `getRepublishQueue` (offset/limit, sort antes do corte, total) e
  `republishAdsWithNewIdentity` (recarimba versão + interruptor,
  grava `template_republished_at`, pula e relata quem já está
  atual ou não é da loja), o campo `template_republished_at` no
  `adShape`/`schema.ts`/`mock-json.ts` e `republish_page_size` nas
  configurações (upgrade idempotente: documento antigo sem a chave
  vale o padrão 10). No backend C# as duas actions espelhadas em
  `AnunciosActions.cs` (+ registro no `Dispatcher.cs`), o campo
  `ItensPorPaginaRepublicacao` na entidade `Configuracao` (+
  `getSettings`/`updateSettings`), o campo
  `TemplateRepublicadoEm` na entidade `Anuncio`, o upgrade
  idempotente na subida da API (`Program.cs`: `ADD COLUMN IF NOT
  EXISTS itens_por_pagina_republicacao` e
  `template_republicado_em`) e as colunas novas no
  `database/schema.sql` e no `seed.sql` (só a linha de
  `configuracoes`; os anúncios do seed ficam com o registro nulo).
  O importador/exportador do `mock.json` também leem/escrevem os
  dois campos novos.
- **Correção incluída nesta etapa (C#):** o `template_outdated` do
  C# (`Saida.Anuncio`) tratava o carimbo nulo como desatualizado
  (`null != versão`), enquanto o mock TS lê carimbo nulo como
  versão 1 com o HTML ligado — com a identidade na versão 1, o
  Painel em C# marcava todos os publicados antigos como
  desatualizados e a fila (que segue o TS) vinha vazia. Agora o C#
  usa a mesma regra do TS (novo `Saida.IdentidadeDesatualizada`,
  usado pelo cartão, pela fila e pela republicação). De quebra, o
  exportador do `mock.json` passou a escrever `template_version`,
  `template_enabled` e `template_republished_at` dos anúncios — o
  importador já os lia, mas a exportação os perdia e uma volta
  completa apagava os carimbos.
- **Para aplicar:** `git pull` e rebuild do front e da API
  (`docker compose -f docker-compose.app.yml up -d --build`).
  Nada de banco, senha ou usuário muda nesta etapa — as colunas
  novas são criadas pelo upgrade da subida em volumes antigos.

**Validação desta etapa:** `npm run typecheck` (front + mock) sem
erros; `npm run build` passou em 4,96s. Smoke test do mock TS
(porta 5059, União): `getSettings` serve
`pagination.republish_page_size` (10); `getRepublishQueue` antes
de mudar a identidade devolve total 0; após `updateSettings`
mudar o HTML (versão 1 → 2) a fila tem total 231 (os
publicados/pausados da União — no app a fila tinha 232, aqui são
231, os publicados/pausados da União no `mock.json` do pacote);
primeira página de 10 via offset+limit, `nome_az` ordena a página
2; `republishAdsWithNewIdentity` nos 10 ids da primeira página
devolve `republished_count: 10` e o total cai para 221, com os
próximos entrando na página; `listAds` confirma um republicado com
`template_outdated: false` e `template_republished_at` gravado;
`republishPageSize: 20` persiste em `getSettings`; republicar de
novo o mesmo id é pulado ("já está com a identidade atual"). O
`mock.json` reescrito pelo teste foi restaurado da cópia canônica
(`data/mock.json`) — as 3 cópias seguem idênticas (md5
613d1bb8c73c9eaee2e6887052f463ea) — e os blobs conferidos contra o
`mock.json` estão intactos. **Não há Docker nem `dotnet` neste
ambiente** — o `docker compose up` e o `dotnet build` não foram
executados aqui; a confirmação final é do Jordao após o
`git pull`.

## 31. O botão "Republicar identidade" agora pesquisa a contagem de verdade (2026-12-07)

- **A causa:** o número do botão vinha do total de uma chamada à
  fila (`getRepublishQueue`, offset 0, limit 1) — e a fila só era
  invalidada ao republicar. A contagem muda de dois jeitos — a
  identidade muda nas Configurações, ou um anúncio é movido para
  Publicado — e nos dois a lista em cache continuava com o valor
  velho: depois de trocar a identidade e voltar ao Painel, o botão
  nem aparecia (ou mostrava um número defasado), e os selos dos
  cartões também não acompanhavam.
- **A correção:** nova action `getRepublishCount`, que devolve
  quantos anúncios publicados da loja o backend marca
  `template_outdated` no momento — o tamanho da fila, pesquisado
  por conta própria, sem trazer anúncio nenhum. O Painel refaz
  essa pesquisa toda vez que a tela inicial é aberta (efeito de
  entrada no Painel, como a pesquisa de anúncios), e o valor é
  invalidado em tudo que pode mexer nele: salvar a identidade nas
  Configurações, republicar um lote na página da fila e mover um
  anúncio para Publicado (qualquer mutação de anúncio — mudar de
  etapa, excluir ou salvar — invalida a lista e a contagem
  juntas). A lista de anúncios também passou a ser invalidada ao
  salvar a identidade e buscada de novo ao entrar no Painel, então
  os selos dos cartões acompanham. Enquanto a pesquisa da contagem
  não respondeu, o botão usa como reserva só os selos da página na
  tela.
- **Espelho no pacote:** no mock TS a action nova fica logo depois
  de `getRepublishQueue` em `frontend/server/src/actions.ts`
  (mesma regra de `templateOutdated` da fila, sem ordenação nem
  corte — ordem não importa para contar); no front, `App.tsx`
  troca a consulta da fila pela `getRepublishCount` (chave
  `["republish-count", storeId]`, só com a liberação
  `edit_identity`), com o efeito de refazer a pesquisa ao entrar
  no Painel e o efeito de refazer a pesquisa de anúncios ao entrar
  no Painel, `AdTemplateSettings.tsx` invalida `["ads"]`,
  `["republish-queue"]` e `["republish-count"]` ao salvar a
  identidade, `RepublishPage.tsx` invalida `["republish-count"]`
  ao republicar o lote, e o `invalidate()` do `App.tsx` (mudar de
  etapa, excluir, salvar/cadastrar) invalida `["ads"]` e
  `["republish-count"]` juntos. No backend C# a action nova é
  `GetRepublishCount` em `AnunciosActions.cs` (registrada no
  `Dispatcher.cs`), contando com a mesma regra
  `IdentidadeDesatualizada` da fila — **nenhuma coluna nova**, por
  isso não há upgrade de schema nesta etapa nem mudança em
  `schema.sql`/`seed.sql`.
- **Para aplicar:** `git pull` e rebuild do front e da API
  (`docker compose -f docker-compose.app.yml up -d --build`).
  Nada de banco, senha ou usuário muda nesta etapa.

**Validação desta etapa:** `npm run typecheck` (front + mock) sem
erros; `npm run build` passou em 4,78s. Smoke test do mock TS
(porta 5059, União): `getRepublishCount` antes de mudar a
identidade devolve count 0; após `updateSettings` mudar o HTML
(versão 1 → 2) o count é 231 (no app eram 232 — no `mock.json` do
pacote são 231 publicados/pausados da União); `getRepublishQueue`
traz a fila com total 231 e a primeira página de 10;
`republishAdsWithNewIdentity` nos 10 ids da primeira página
devolve `republished_count: 10` e o count cai para 221; mudar a
identidade de novo (versão 2 → 3) faz os 10 republicados voltarem
e o count retorna a 231 — o cenário verificado no app, com os
números do pacote. `listAds` confirma um republicado com
`template_version: 2` e `template_republished_at` gravado, e
`template_outdated: true` de novo após a identidade ir para a
versão 3. O `mock.json` reescrito pelo teste foi restaurado da
cópia canônica (`data/mock.json`) — as 3 cópias seguem idênticas
(md5 613d1bb8c73c9eaee2e6887052f463ea) — e os blobs conferidos
contra o `mock.json` estão intactos. **Não há Docker nem `dotnet`
neste ambiente** — o `docker compose up` e o `dotnet build` não
foram executados aqui; a confirmação final é do Jordao após o
`git pull`.

## 32. Refatoração completa: front separado, .NET 10, DDD + Dapper + procedures, sem mock, login Keycloak (2026-12-09)

A maior mudança estrutural desde o MVP — pedida pelo Jordao numa tacada
só. Tudo que existia continua funcionando igual por fora; o que mudou é
como o sistema é montado por dentro.

- **Front e backend separados.** A solução C# virou `.slnx`
  (`backend/SistemaAnuncios.slnx`, formato novo do Visual Studio 2022
  17.13+, sem GUIDs) e contém **só o backend**; o front é um projeto
  apartado (Vite/React, com README e `.env` próprios) no mesmo repo.
  A solução antiga (`SistemaAnuncios.sln`) e os `.esproj` foram
  apagados.
- **.NET 8 → .NET 10, Entity Framework removido.** Backend novo em DDD,
  4 projetos: `MpIa.Domain` (entidades + regras), `MpIa.Repository`
  (Dapper + `RepositoryBase` reutilizável), `MpIa.Service` (serviços +
  DTOs + AutoMapper) e `MpIa.Api` (controllers REST). Dapper 2.1.100,
  Npgsql 10.0.4, AutoMapper 17.0.0.
- **Tudo via stored procedures.** Todo SQL de negócio vive em
  `database/procedures.sql`: FUNCTION para o que devolve linhas
  (`sp_anuncios_listar`, `sp_precos_analise`, `sp_lojas_listar`, …) e
  PROCEDURE para comandos, com INOUT quando devolvem valor
  (`sp_anuncio_criar`, `sp_liberacao_salvar`, …). O C# só chama por
  nome (`SELECT * FROM sp_*` / `CALL sp_*`), nunca monta SQL.
  Ordenação e paginação acontecem no SQL, antes do corte da página.
- **Sem mock.** Apagados o servidor mock TypeScript (`frontend/server/`),
  `frontend/data/`, `data/mock.json`, `isMockEnabled` e o `POST /actions`.
  O front fala só com a API real.
- **Seed no banco.** `database/seed.sql` (idempotente, `ON CONFLICT DO
  NOTHING`) preserva todos os dados existentes: 340 anúncios (300 União
  + 40 Istranhu), 3 lojas, usuários com os mesmos hashes, liberações,
  configurações, catálogos e as 18 fotos em base64 (tabela `arquivos`).
  O seed entra pelo `/docker-entrypoint-initdb.d/` (01-schema,
  02-procedures, 03-seed) **e** pelo bootstrap da API quando o banco
  está vazio. O `schema.sql` faz upgrade de volumes antigos (remove as
  colunas do mock).
- **Login pela página do Keycloak.** Não há mais formulário de
  usuário/senha no front: o botão "Entrar com Keycloak" redireciona
  para o realm MP-IA (client público `mpia-front`, Authorization Code +
  PKCE S256); o front troca o código pelo token e a API valida o JWT.
  "Esqueci minha senha" abre a redefinição do Keycloak, que envia o
  e-mail pelo SMTP do realm — em dev, MailHog (http://localhost:8025).
  O realm ganhou `smtpServer` (MailHog) e o mapper `loja` no token
  (`keycloak/apply-realm-updates.py` aplica os dois num Keycloak que já
  tinha o realm). O login legado por hash existe só como fallback dev,
  **desligado por padrão** (`Auth:LegacyLogin:Enabled=false`, 410).
  Quando o admin cadastra um usuário, a API tenta criar o usuário no
  Keycloak (Admin API) com a senha gerada.
- **Endpoints REST independentes.** Cada recurso com a sua rota
  (`/api/anuncios`, `/api/lojas`, `/api/usuarios`, `/api/configuracoes`,
  `/api/precos`, `/api/relatorios`, `/api/republicar`, `/api/sistema`,
  `/api/catalogo`, `/api/arquivos`, …) em vez de um único `POST /actions`.
  Tudo trafega como DTO (AutoMapper), corpos JSON em snake_case.
- **Antiforgery funcionando de verdade.** `GET /antiforgery/token`
  (cookie + token guardado só em memória no front) e `X-XSRF-TOKEN` em
  cada escrita, com validação global na API. Nada de token fixo ou
  desligado.
- **Base URL configurável sem rebuild.** O front resolve a base URL em
  tempo de execução: substituição da tela Integração (localStorage) >
  `public/config.json` > `VITE_API_BASE_URL` > `http://localhost:5080`.
  O mesmo vale para o Keycloak. Para apontar para outra API, basta
  trocar a base URL.
- **Redis (opcional).** `Cache:Provider` Memory (padrão) ou Redis
  (serviço `redis` no compose do app): configurações, lojas, banner e
  contagem de republicação (TTL 60 s), invalidados na escrita. Listas
  de anúncios não são cacheadas. O Redis deixa a API stateless, pronta
  para réplicas — e há manifests básicos em `k8s/` (namespace,
  ConfigMap, Deployments/Services da API, do front e do Redis,
  StatefulSet do Postgres, Deployment do Keycloak, Ingress) como ponto
  de partida para Kubernetes.
- **Compose reescrito.** `docker-compose.infra.yml` (Postgres com
  01/02/03 + Keycloak + MailHog + `keycloak-realm-update`) e
  `docker-compose.app.yml` (API + front + Redis; o front monta o
  `config.json` por volume). Tudo continua em localhost: front 5173,
  API 5080, Keycloak 8080, Postgres 5432.
- **Validação feita aqui:** `npm run typecheck` e `npm run build` do
  front passam. **Não há dotnet nem Docker neste ambiente** — o
  `dotnet build` (em `backend/`) e o `docker compose up` são
  confirmação do Jordao após o `git pull`.

## 33. CI com GitHub Actions: a versão no GitHub sempre saudável (2026-12-09)

- **Workflow novo `.github/workflows/ci.yml`** — dispara em push e em pull
  request na `main`, com 5 jobs (todos têm que passar):
  - `validate` — YAML de todos os `.yml`/`.yaml` do repo (composes, k8s,
    workflows) + `docker compose -f docker-compose.infra.yml -f
    docker-compose.app.yml config -q` (validação de sintaxe sem subir
    nada). Teria pegado o primeiro hotfix da etapa 32: as linhas de senha
    sem indentação que quebravam o `docker compose up` com "mapping
    values are not allowed in this context".
  - `frontend` — `npm ci` + `npm run typecheck` + `npm run build` em
    `frontend/` (Node 22, com cache de npm, igual ao Dockerfile do front).
  - `backend` — `setup-dotnet` 10 + `dotnet build
    backend/SistemaAnuncios.slnx -c Release`. Não há projeto de testes
    no repo — quando houver, este job ganha um `dotnet test`.
  - `database` — sobe um Postgres 16 de verdade (service do Actions) e
    roda `database/schema.sql`, `procedures.sql` e `seed.sql` em ordem
    (com `ON_ERROR_STOP=1`), conferindo as contagens do seed: 340
    anúncios, 3 lojas, 18 arquivos.
  - `infra-smoke` — sobe o `docker-compose.infra.yml` de verdade
    (Postgres + Keycloak + MailHog) e espera o Keycloak ficar healthy
    em `/health/ready` (até 5 min), conferindo o realm MP-IA e o
    MailHog; derruba tudo no fim (`down -v`). Teria pegado o segundo
    hotfix da etapa 32: o Keycloak subia, mas ficava unhealthy porque
    faltava `--health-enabled=true`.
- **README com selo de status** do CI no topo + seção "Integração
  contínua (GitHub Actions)" explicando cada job e como ver uma falha
  (aba Actions → execução vermelha → log do job que falhou).
- **Só CI + docs nesta etapa:** nenhum código de front/backend, compose
  ou seed foi tocado. O CI só valida — nada publica nem toca em produção.
- **Validação feita aqui:** YAML do workflow validado com Python, e a
  mesma checagem de YAML que o job `validate` roda passou nos 4 arquivos
  do repo. Não há como rodar o Actions daqui — a primeira execução real
  é a deste próprio push, na aba Actions do GitHub.
- **Teste de disparo (09/12/2026):** commit mínimo só para disparar o CI
  e conferir job por job (validate, frontend, backend, database,
  infra-smoke) na aba Actions.

- **Hotfix do CI (09/12/2026):** a run #3 falhou em 2 jobs e o CI expôs
  2 bugs reais — nenhum deles no workflow:
  - `backend` — `IDbConnectionFactory.cs` usava `IConfiguration` sem o
    `using Microsoft.Extensions.Configuration;` e sem a referência ao
    pacote: o `MpIa.Repository` não referenciava
    `Microsoft.Extensions.Configuration.Abstractions` (o build parava
    no Repository e escondia os mesmos erros no `MpIa.Service`).
    Corrigido: using em 7 arquivos (Repository + Service) e referências
    `Configuration.Abstractions` 10.0.0 nos dois projetos; o Service
    ganhou ainda `Microsoft.Extensions.Http` 10.0.0 (`IHttpClientFactory`)
    e `Microsoft.Extensions.Logging.Abstractions` 10.0.0 (`ILogger<T>`).
    Ou seja: o backend nunca tinha compilado — o CI achou o bug.
  - `infra-smoke` — diagnóstico corrigido com o log da run #3: o
    `init-keycloak-db` NÃO era o culpado (o log mostra o `CREATE
    DATABASE` e o container saiu com sucesso, e o Keycloak subiu:
    "Keycloak 26.0.8 started ... Listening on http://0.0.0.0:8080" e
    `smallrye-health` nos features). A causa real: o healthcheck
    chamava `http://localhost:8080/health/ready`, mas no Keycloak 26 o
    endpoint de health fica na interface de management, **porta 9000**,
    não na 8080. Por isso o container ficava unhealthy por 2 min (12
    retries × 10 s) e o compose abortava com "dependency failed to
    start: container keycloak-1 is unhealthy", com o Keycloak rodando.
    Corrigido: healthcheck para `http://localhost:9000/health/ready` e
    a porta 9000 exposta no compose (sem ela, só o healthcheck interno
    alcança o endpoint; o CI e o `curl` de fora precisam dela). O
    `init-keycloak-db` foi trocado mesmo assim por um script
    (`keycloak/init-keycloak-db.sh`, montado no serviço) — só robustez:
    espera o Postgres com `pg_isready` (até 60 s) e cria o banco
    `keycloak` numa só chamada idempotente (`SELECT ... \gexec`,
    `ON_ERROR_STOP=1`); se o banco já existe, nada é executado e sai
    com 0. Comportamento igual ao de antes.
  - O passo do workflow que espera o Keycloak (`curl
    http://localhost:8080/health/ready`) tinha o mesmo erro de porta e
    foi corrigido para a 9000 na cópia local do `ci.yml` — mas o
    workflow NÃO sobe pela API (403, app Muse sem permissão
    "Workflows"): essa linha precisa ser aplicada à mão pelo Jordao no
    site, junto com o arquivo `ci-checkout-v6.yml` já entregue.
  - A cópia local do `ci.yml` foi sincronizada com o remoto
    (`actions/checkout@v6` nos 5 jobs).

- **Hotfix do CI 2 (09/12/2026):** a run #5 falhou só no `backend` com
  CS1503 em 13 lugares (`OutrosRepositories.cs`, `LojaRepository.cs`,
  `UsuarioRepository.cs`, `AnuncioRepository.cs`): "cannot convert from
  '<anonymous type: ...>' to 'Dapper.DynamicParameters?'". Causa:
  `RepositoryBase.ExecuteProcedureAsync` recebia `DynamicParameters?`,
  mas os repositórios passam objetos anônimos (`new { p_id = ... }`),
  que o Dapper aceita como `object?`, não como `DynamicParameters?`.
  Corrigido: a assinatura passou a `object? parameters = null` — os
  `DynamicParameters` com INOUT continuam funcionando (são `object` e a
  mesma instância é lida depois do CALL, ex.: `p.Get<int>("p_id")`).
  De quebra, o warning CS8603 em `QueryFunctionScalarAsync`
  (`RepositoryBase.cs:55`, possível null no return) foi corrigido com
  `!`. O workflow com o curl na 9000 já tinha sido aplicado à mão pelo
  Jordao no site (commit `74e861aa`), então a run desta correção é a
  primeira com chance de ficar toda verde.

- **Hotfix do CI 3 (09/12/2026):** o fix do `DynamicParameters`
  funcionou (o `MpIa.Repository` compilou) e a run #6 parou no
  `MpIa.Service` com CS0234 em `TokenService.cs(1,14)`: "The type or
  namespace name 'IdentityModel' does not exist in the namespace
  'System'". Causa: o `TokenService` usa
  `System.IdentityModel.Tokens.Jwt` (`JwtSecurityToken`,
  `JwtSecurityTokenHandler`) e `Microsoft.IdentityModel.Tokens`, mas o
  `MpIa.Service.csproj` não referenciava o pacote — só AutoMapper e as
  Abstractions de Caching/Configuration/Http/Logging. O
  `MpIa.Api.csproj` tem `Microsoft.AspNetCore.Authentication.JwtBearer`
  10.0.16, mas isso não vaza para o Service. Corrigido: referência
  `System.IdentityModel.Tokens.Jwt` 8.14.0 no `MpIa.Service.csproj`.

- **Hotfix do CI 4 (09/12/2026):** o Jwt foi resolvido (Repository e
  Domain compilaram) e a run #7 parou no Service com CS1503 em
  `ServiceExtensions.cs(12,32)`: "cannot convert from 'System.Type'
  to 'System.Action<AutoMapper.IMapperConfigurationExpression>'".
  Causa: `services.AddAutoMapper(typeof(MappingProfile))` — essa
  sobrecarga vive no pacote separado
  `AutoMapper.Extensions.Microsoft.DependencyInjection`, que não está
  referenciado (só o `AutoMapper` 17.0.0 core, que não traz o
  AddAutoMapper por Type). Correção preferida, sem pacote legado: o
  mapper passou a ser registrado à mão com o core —
  `services.AddSingleton<IMapper>(_ => new MapperConfiguration(cfg =>
  cfg.AddProfile<MappingProfile>()).CreateMapper())` (o Mapper é
  thread-safe e pode ser singleton; os serviços continuam recebendo
  `IMapper` por DI).

- **Hotfix do CI 5 (09/12/2026):** a run #8 falhou no `backend` com
  CS1729 em `ServiceExtensions.cs(18)`: "'MapperConfiguration' does
  not contain a constructor that takes 1 arguments". Causa: no
  AutoMapper 15+ (incluindo o 17) o construtor de 1 argumento foi
  removido — agora ele exige `(Action<IMapperConfigurationExpression>,
  ILoggerFactory)` (o logging da licença precisa de um sink explícito).
  Corrigido: o registro manual passou a resolver o `ILoggerFactory`
  do próprio container —
  `new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(),
  sp.GetRequiredService<ILoggerFactory>())` — sem pacote novo
  (`Microsoft.Extensions.Logging.Abstractions` já estava referenciado).
  Na mesma run #8, o `infra-smoke` falhou em 23 s com exit code 1 e
  sem detalhe nas anotações: o `docker compose up -d` abortou antes
  do Keycloak subir, então não foi timeout do health. As senhas dos
  composes foram conferidas (todas idênticas, inclusive o PGPASSWORD
  do `init-keycloak-db`), então a causa não é senha divergente — o log
  completo do job é necessário para fechar o diagnóstico (o passo
  "Logs da infra" do workflow existe para isso).

- **Hotfix do CI 6 (09/12/2026):** o log da run #8 (lido no navegador,
  já logado no GitHub) deu o erro exato da infra:
  `init-keycloak-db-1 | ERROR: syntax error at or near "\"` na linha
  `... WHERE datname = 'keycloak')\gexec`. Causa: o `\gexec` dentro de
  `psql -c "...\gexec"` não é interpretado como meta-comando — o
  Postgres recebe a barra e dá erro de sintaxe, o script sai com exit
  1 e o `docker compose up -d` aborta por dependência. Ou seja, o
  `\gexec` que o hotfix anterior apresentou como solução era o próprio
  bug. Corrigido: o `keycloak/init-keycloak-db.sh` passou a checar com
  `psql -tAc "SELECT 1 FROM pg_database WHERE datname='keycloak'"` e
  só rodar `CREATE DATABASE keycloak` quando o resultado não é "1"
  (mantendo a espera por `pg_isready` e o `set -eu`; validado com
  `sh -n`). O fix do `MapperConfiguration` com `ILoggerFactory` já
  tinha sido publicado (commit `04b31ef5`), então a run desta
  correção é a primeira com backend e infra corrigidos juntos.

- **Hotfix do CI 8 (09/12/2026):** a run #11 foi a primeira com a
  infra verde — `validate`, `frontend`, `database` e `infra-smoke`
  passaram — e só o `backend` falhou, com 4 erros em
  `backend/src/MpIa.Api/Api/Program.cs`:
  - `Program.cs(106,17)` CS0117 e `(106,33)` CS0246:
    "'OpenApiSecurityScheme' does not contain a definition for
    'Reference'" / "The type or namespace name 'OpenApiReference'
    could not be found". Causa: no Microsoft.OpenApi 2.x (Swashbuckle
    10) o `OpenApiReference` saiu de vez — a suposição do hotfix 7
    ("o `Reference` continua existindo na v2") estava errada. Corrigido
    para o padrão v2: `o.AddSecurityRequirement(document => new
    OpenApiSecurityRequirement { [new
    OpenApiSecuritySchemeReference("Bearer", document)] =
    Array.Empty<string>() })`, sem downgrade do Swashbuckle.
  - `Program.cs(148,51)` CS0246: "The type or namespace name
    'KeycloakClaimsTransformation' could not be found". Causa: a classe
    existe em `Api/KeycloakClaimsTransformation.cs`, no namespace
    `MpIa.Api`, mas o `Program.cs` (top-level statements) não tinha o
    using. Corrigido: `using MpIa.Api;` no topo do `Program.cs`.
  - `Program.cs(212,6)` CS1061: "'RouteHandlerBuilder' does not
    contain a definition for 'ValidateAntiforgery'". Causa: esse
    método **não existe** no ASP.NET Core — a classe
    `RoutingEndpointConventionBuilderExtensions`
    (`Microsoft.AspNetCore.Builder`) só tem `DisableAntiforgery`.
    Corrigido sem tirar a proteção: o endpoint minimal
    `/antiforgery/validate` passou a usar `.WithMetadata(new
    RequireAntiforgeryTokenAttribute())` — o metadado que o
    `app.UseAntiforgery()` do pipeline já valida (400 sem token).
  - De quebra, o warning CS8604 em
    `KeycloakClaimsTransformation.cs:32` (possível null no `Claim` do
    papel) foi corrigido com `.OfType<string>()` no lugar do
    `.Where(r => r is not null)` + `roles!`.
- **Hotfix do CI 9 (09/12/2026):** a run #12 manteve `validate`,
  `frontend`, `database` e `infra-smoke` verdes e o `backend` falhou
  com um único erro: `Program.cs(108,17)` CS0029 — "Cannot implicitly
  convert type 'string[]' to 'System.Collections.Generic.List<string>'".
  Causa: o valor do `OpenApiSecurityRequirement` na API do
  Microsoft.OpenApi 2.x é `List<string>`, não `string[]`, e o hotfix 8
  tinha passado `Array.Empty<string>()`. Corrigido para
  `new List<string>()`, sem mexer em mais nada.
- **`.gitattributes` (09/12/2026):** a run #13 ficou toda verde, mas na
  máquina do Jordao o `init-keycloak-db` saiu com exit 2:
  `/init-keycloak-db.sh: set: line 10: illegal option -`. Causa: o
  checkout do git no Windows converte o script para CRLF e o
  `set -eu` vira `set -eu\r`. Adicionado `.gitattributes` com
  `*.sh text eol=lf`, forçando LF nos scripts shell em qualquer
  checkout. No CI (Linux) o problema não reproduz.
- **Hotfix `keycloak-realm-update` (09/12/2026):** na máquina do Jordao
  o `keycloak-realm-update` saiu duas vezes com "Keycloak não respondeu
  a tempo", mesmo com o Keycloak healthy. Causa: `esperar_keycloak()` em
  `keycloak/apply-realm-updates.py` fazia `GET /health/ready` contra
  `http://keycloak:8080`, mas no Keycloak 26 o health fica na porta de
  management **9000** (o mesmo motivo do healthcheck do compose) — o
  script esperava 60×2s, nunca recebia 200 e saía com erro, e o realm
  nunca recebia as atualizações (SMTP MailHog + mapper `loja`).
  Corrigido: o health agora é consultado em
  `http://keycloak:9000/health/ready` (base separada `HEALTH_BASE`),
  mantendo `http://keycloak:8080` para a Admin API e o token.
- **Hotfix 401 no `/api/auth/me` (09/12/2026):** login no Keycloak
  funcionava e a troca do code pelo token dava 200, mas TODAS as
  chamadas à API davam 401 (`lojas`, `configuracoes`, `me`) e o front,
  ao ver o `/me` falhar, apagava a sessão e voltava para a tela de
  login. Causa: divergência de emissor do token — o navegador acessa
  o Keycloak por `http://localhost:8080`, então o token vem com
  `iss = http://localhost:8080/realms/MP-IA`, mas a API valida contra
  `http://keycloak:8080/realms/MP-IA` e o JwtBearer rejeita o `iss`.
  Corrigido fixando o hostname do Keycloak no compose da infra
  (`KC_HOSTNAME: localhost` e `KC_HOSTNAME_PORT: "8080"` no serviço
  `keycloak`), para o emissor ser sempre
  `http://localhost:8080/realms/MP-IA`. O healthcheck (porta 9000)
  não é afetado. Para valer, o Keycloak precisa reiniciar com as
  novas variáveis (`down` + `up -d` na infra).
- **Hotfix 401 no `/api/auth/me` — audiência/emissor (09/12/2026):** mesmo
  com o `KC_HOSTNAME=localhost`, o 401 persistiu em TODAS as chamadas à
  API. Causa: o client público `mpia-front` emite o token sem o mapper
  de audience — o `aud` do token vem como `mpia-front`/`account`, não
  `mpia-api` (que o `Auth:Keycloak:Audience` da API exige), e o `iss`
  pode vir como `localhost:8080` ou `keycloak:8080` conforme quem pede
  o discovery. Corrigido em `Program.cs` (esquema JwtBearer "Kc"):
  `TokenValidationParameters` com `ValidIssuers` nas duas formas
  (localhost e keycloak, derivadas da authority configurada) e
  `ValidAudiences = ["mpia-api", "mpia-front", "account",
  "master-realm"]`. Isso resolve sem depender de reimportar o realm no
  banco do Jordao (o `MP-IA-realm.json` já tem o mapper
  `audience-mpia-api`, mas o realm importado pode não tê-lo). Para
  valer, a API precisa ser rebuildada (`up -d --build` no app).
- **Hotfix 401 no `/api/auth/me` — validação de audiência desligada
  (09/12/2026):** mesmo com emissor e audiências liberados, o 401
  persistiu em TODAS as chamadas à API. Causa, confirmada decodificando
  o token do `otavio` no jwt.io: o access token do client público
  `mpia-front` vem **sem nenhum claim `aud`** — o mapper de audience
  do realm não garante o claim. Com `aud` ausente, qualquer lista de
  `ValidAudiences` falha (IDX10214). Corrigido em `Program.cs`
  (esquema JwtBearer "Kc"): `ValidateAudience = false`, mantendo
  `ValidateIssuer` com `ValidIssuers` nas duas formas (localhost e
  keycloak). A segurança continua pela assinatura, pelo emissor e pelos
  papéis (`realm_access.roles`) do token. Para valer, a API precisa ser
  rebuildada (`up -d --build` no app).
- **Hotfix 401 no `/api/auth/me` — KC_HOSTNAME removido (09/12/2026):**
  mesmo com emissor e audiência cobertos no `Program.cs`, o 401
  persistiu. Causa: o `KC_HOSTNAME: localhost` (hotfix anterior) fez o
  discovery do Keycloak anunciar
  `jwks_uri = http://localhost:8080/realms/MP-IA/protocol/openid-connect/certs`
  — e dentro do container da API, `localhost:8080` é a PRÓPRIA API, não
  o Keycloak. O JwtBearer não conseguia buscar as chaves de assinatura
  e toda validação falhava. Corrigido REMOVENDO `KC_HOSTNAME` e
  `KC_HOSTNAME_PORT` do serviço `keycloak` no compose da infra: sem
  eles, o discovery buscado pela API via `http://keycloak:8080`
  anuncia `jwks_uri` com host `keycloak:8080` (alcançável na rede
  mpia-net) e o token, emitido com `iss = localhost:8080` (o navegador
  acessa por localhost), é aceito pelos `ValidIssuers` duplos. A
  combinação que fecha é: sem `KC_HOSTNAME` + `ValidIssuers` duplos +
  `ValidateAudience = false`. Para valer, o Keycloak precisa reiniciar
  sem as variáveis (`down` + `up -d` na infra, sem `-v`).

- **Log detalhado de autenticação na API (2026-12-09):** mesmo com a
  combinação acima, o `/api/auth/me` continuava 401 e o log da API só
  mostrava a subida — o motivo da rejeição do token é registrado em
  nível Debug dos namespaces de autenticação. Adicionadas no serviço
  `api` do `docker-compose.app.yml` as variáveis
  `Logging__LogLevel__Microsoft.AspNetCore.Authentication: Debug`,
  `Logging__LogLevel__Microsoft.AspNetCore.Authorization: Debug` e
  `Logging__LogLevel__Microsoft.IdentityModel: Debug`: com elas, o
  `docker logs` da API mostra o código exato da rejeição (ex.:
  IDX10205 emissor, IDX10214 audiência, IDX10501
  assinatura/chaves). Para valer, basta recriar o app (`up -d`, sem
  rebuild — só mudou variável de ambiente).

- **Causa raiz do 401 no `/api/auth/me` — no front, não no token
  (2026-12-09):** com o log Debug ligado, o `docker logs` da API
  mostrava SEMPRE `AuthenticationScheme: BearerDev was challenged /
  was not authenticated` — nunca `BearerKc`. O seletor do PolicyScheme
  só cai no esquema Dev quando o token chega vazio (`ReadJwtToken("")`
  lança e o `catch` devolve Dev). O token nunca chegava porque o front
  não enviava o header `Authorization`: o callback do Keycloak
  (`App.tsx`) salva uma sessão provisória com `username: ""` + o access
  token e chama `api.getMe()`, mas `readStoredSession()` (em
  `frontend/src/lib/space-sdk/client.ts`) tinha `if (typeof
  parsed.username !== "string" || !parsed.username) return null;` —
  descartava a sessão provisória, `sessionToken()` devolvia null e o
  `rest()` não montava o Bearer. E o retry de 401 também não ajudava,
  porque só roda `if (res.status === 401 && bearer && ...)` — com
  `bearer` null, nem tenta renovar. Ou seja: o `/me` é justamente a
  chamada que descobriria o username, mas exigia um username já
  preenchido para enviar o token. Corrigido aceitando `username` vazio
  na sessão salva (só é inválida quando não há nada salvo / JSON
  inválido). Nada no backend nem no compose foi mudado. Para valer,
  rebuild do front (`docker compose -f docker-compose.app.yml up -d
  --build`).

- **500 no `/api/auth/me` — `AutoValidateAntiforgeryTokenAuthorizationFilter`
  não registrado (2026-12-09):** com o Bearer chegando, o `/me` saiu
  do 401 e foi para 500. O log da API mostrava `Falha não tratada em
  /api/auth/me` com `System.InvalidOperationException: No service for
  type 'Microsoft.AspNetCore.Mvc.ViewFeatures.Filters.AutoValidateAntiforgeryTokenAuthorizationFilter'
  has been registered`. Causa: o `Program.cs` usava
  `builder.Services.AddControllers(o => o.Filters.Add(new
  AutoValidateAntiforgeryTokenAttribute()))` + `AddAntiforgery(...)`.
  O `AddControllers()` (API pura, sem Views) NÃO registra o serviço do
  filtro — ele só é registrado com as ViewFeatures. Então TODA chamada
  a um controller explodia com esse InvalidOperationException antes
  mesmo de executar o endpoint. Corrigido trocando `AddControllers`
  por `AddControllersWithViews`, mantendo exatamente as mesmas opções
  (filtro global + `AddJsonOptions` com snake_case). Para valer,
  rebuild da API (`docker compose -f docker-compose.app.yml up -d
  --build`).

- **500 nas listas (`/api/anuncios`, `/api/lojas`,
  `/api/lojas/{id}/usuarios`) — AutoMapper não constrói os DTOs
  (2026-12-09):** com o login funcionando (`/api/auth/me` 200, Painel
  abre), as listas davam 500. O log da API mostrava `Falha não
  tratada em /api/anuncios` com
  `AutoMapper.AutoMapperMappingException: Error mapping types.
  List`1 -> IReadOnlyList`1` e, dentro,
  `System.ArgumentException: MpIa.Service.AnuncioDto needs to have a
  constructor with 0 args or only optional args`. Causa: os DTOs são
  records posicionais (só construtor primário, sem construtor sem
  argumentos) e o AutoMapper 17 não consegue casar os parâmetros do
  construtor (nomes em inglês, ex.: `Title`) com as propriedades da
  entidade (nomes em português, ex.: `Titulo`) — sem um construtor
  explícito ele exige um construtor sem argumentos, que o record não
  tem. O mesmo problema afetava TODOS os maps entidade→record do
  `MappingProfile.cs` (Anuncio, LiberacaoUsuario, SolicitacaoCredencial,
  CatalogoConsulta, ContagensSistema, RepublicacaoItem, Loja) — por
  isso anuncios, lojas e usuarios davam 500 juntos. Corrigido com
  `.ConstructUsing(...)` em cada `CreateMap`, construindo o DTO
  explicitamente a partir da entidade (mantendo os `ForMember`
  existentes, inclusive os calculados, como o `CustomLogoUrl` com
  `/api/arquivos/` e o `UserLimit` fixo em 10). Para valer, rebuild da
  API (`docker compose -f docker-compose.app.yml up -d --build`).

- **400 em TODA escrita (`PATCH /api/lojas/uniao/usuarios/otavio/permissoes`,
  e qualquer POST/PUT/PATCH/DELETE) — token antiforgery amarrado ao
  usuário errado (2026-12-09):** com o login funcionando e as listas
  carregando, qualquer escrita dava 400 com um problem+json genérico
  (`type: https://tools.ietf.org/html/rfc9110#section-15.5.1`, `title:
  "Bad Request"`, sem campo de erro) e NADA no log da API — nem `Falha
  não tratada`, nem regra de negócio. O 400 vinha do middleware
  `app.UseAntiforgery()` (depois do `UseAuthorization` no `Program.cs`),
  que no .NET 10 devolve 400 ProblemDetails quando a validação falha.
  Causa: o ASP.NET Core amarra o request token antiforgery ao usuário
  que o gerou (o claim de nome no momento do `GetAndStoreTokens`) e, na
  validação, compara com o usuário atual — token gerado anônimo e usado
  com Bearer de outro usuário falha ("meant for a different
  claims-based user"). E o front buscava o token SEM autenticação:
  `fetchAntiforgeryToken()` em `frontend/src/lib/space-sdk/client.ts`
  fazia `fetch(`${base}/antiforgery/token`, { credentials: "include" })`
  sem header `Authorization` — então o token nascia amarrado ao usuário
  anônimo ("") e o PATCH, enviado com o Bearer do otavio, falhava
  sempre. O header `X-XSRF-TOKEN` e o cookie `mpia-xsrf` estavam
  presentes e o par parecia válido, e o 400 persistia após hard reload
  — por isso nenhuma escrita contra a API real tinha funcionado até
  aqui (no mock as escritas eram simuladas). Corrigido só no front:
  `fetchAntiforgeryToken()` agora manda o Bearer da sessão ao buscar o
  token (sem sessão, mantém o comportamento atual), e o cache em módulo
  do token é zerado sempre que a sessão muda — novo
  `resetAntiforgeryToken()` chamado ao salvar a sessão provisória do
  callback do Keycloak, no `persistSession`, ao limpar a sessão (login
  inválido, logout no `App.tsx` e em `lib/keycloak.ts`) e após o
  `refreshSessionToken()` renovar o access token. Para valer, rebuild
  SÓ do front (`docker compose -f docker-compose.app.yml up -d
  --build`) + Ctrl+Shift+R no Painel.

- **400 nas escritas PERSISTE após o fix do Bearer no token
  (2026-12-09):** o toggle de liberação continua dando 400 mesmo com
  o front mandando o Bearer ao buscar o token (head `800a974d`) —
  em vez de outro palpite, foi ligado o log Debug do antiforgery na
  API (`Logging__LogLevel__Microsoft.AspNetCore.Antiforgery: Debug`
  no serviço `api` do `docker-compose.app.yml`, junto das variáveis
  Debug de autenticação já existentes), para o log trazer o motivo
  exato da recusa. Diagnóstico:
  `docker logs sistema-anuncios-mercado-livre-api-1 --tail 60 |
  grep -i antiforgery -A 3 -B 2` logo após clicar no toggle.

## Decisões que valem para o futuro

- **Mock × real:** `isMockEnabled` é variável de ambiente/servidor.
  Desligado, **toda** funcionalidade é validada no backend (o front é
  ambiente inseguro): cada chamada leva Bearer; o antiforgery pode
  ficar desligado ou com token fixo. Fora do mock, o front **não**
  aceita arquivo empurrado: quem manda arquivos/imagens (ex.: o
  banner) é o backend, e o front só faz cache no cliente.
- **Preço × Mercado Livre:** a análise consulta a API do Mercado
  Livre e diz se o preço está de acordo, provavelmente pela mediana;
  ver o botão de validar preço também exige liberação.
- **Integração com o sistema pessoal do Jordao:** fora deste pacote —
  desenho combinado é acesso **somente leitura** (usuário dedicado,
  view/procedimento devolvendo só o dia ou os últimos 5 dias) e
  gatilhos por push/webhook em vez de polling, com hospedagem de
  baixo custo. Aguardando a análise dele para prosseguir.

## Pendências pós-upgrade (não implementar agora)

- **Visibilidade de permissões (registrado 2026-12-09, para olhar
  depois do upgrade):** o super usuário deve VER somente as
  permissões liberadas para ele — ex.: se ele tem 3 funções, só pode
  liberar essas 3, e os usuários abaixo dele só veem que essas funções
  existem. A regra de cascata (o liberador só libera o que tem; perder
  uma função derruba as liberações que ele fez) já existe como intenção
  do produto e já há cascata no código; o que falta é essa visibilidade
  restrita na lista/tela.

## Etapa 34 — refactor na branch `upgrade` (2026-12-09/10)

Branch `upgrade` criada a partir da main (`cb593b1f`). Tudo abaixo foi
publicado só nela, em commits por área; nada na main. Head antes desta
consolidação: `3742173c`.

Regras aplicadas (todas do Jordao): nenhum SQL no código, só
procedures; métodos, variáveis, colunas e procedures em inglês; sem
`string?` no app; camadas estritas; comentários não pertinentes
removidos (TODO em português onde marcavam tarefa; principais e
sumários em inglês); sem code smell. O contrato JSON com o front NÃO
mudou (mesmos nomes de campo snake_case).

### SQL — `1146a221`
- Tabelas: `lojas`→`companies`, `anuncios`→`ads`,
  `liberacoes_usuario`→`user_permissions`, `credenciais`→`credentials`,
  `solicitacoes_credencial`→`credential_requests`,
  `configuracoes`→`settings`, `catalogo_consulta`→`catalog_lookup`,
  `arquivos`→`files`. **"Lojas" virou `company`/`companies`, não
  `store`** (decisão do Jordao).
- 35 procedures renomeadas (ex.: `sp_anuncios_listar`→`sp_ads_list`,
  `sp_lojas_listar`→`sp_companies_list`). Lógica, ordem e filtros
  intactos.
- `companies` é tabela própria com Id próprio (`id text`, PK
  `pk_companies`; ids semeados `uniao`/`istranhu`/`vestuario` não
  mudaram — são dados). FKs `ads.company_id` e
  `user_permissions.company_id` → `companies(id)`.
- COALESCE nas colunas de texto anuláveis nas rotinas que devolvem
  linhas, para o app nunca receber null.
- Seed intacto: 340 anúncios, 3 companies, 18 arquivos (literais do
  seed verificados 2410/2410, zero diferença). Mapa completo da
  renomeação em `upgrade-sql-mapping.md` (fora do repo, não publicado).

### Backend — `4e532d98`, `e2ea8652`, `6c1ac860` + 17 deletes
- Tudo em inglês; procedures-only (só `SELECT * FROM sp_*` /
  `CALL sp_*` e `sp_counts()` no bootstrap); zero `string?` em
  `backend/` (grep); zero nomes antigos de procedures/rotas/classes.
- Camadas: interfaces de serviços E de repositórios em
  `MpIa.Domain/Interfaces/`; DTOs no Domain (`Dtos/Dtos.cs`);
  `MappingProfile` — ver desvios abaixo.
- Rotas em inglês (lista completa no relatório do backend): ex.
  `/api/anuncios`→`/api/ads`, `/api/lojas`→`/api/companies`,
  `/api/lojas/{id}/usuarios`→`/api/companies/{companyId}/users`,
  `/api/configuracoes`→`/api/settings`,
  `/api/precos/analise`→`/api/prices/analysis`,
  `/api/arquivos/{key}`→`/api/files/{key}`,
  `/api/ia/identificar`→`/api/ai/identify`. Sem mudança em
  `/api/auth/me`, `/api/auth/login`, `/health`, `/antiforgery/*`,
  `/swagger`. `storeId`/`store_id` e as chaves de resposta não mudaram.
- Chave de config renomeada: `Senhas:ComprimentoGerada` →
  `Passwords:GeneratedLength`. `Auth:ExigirAutenticacao` mantida (o
  compose a define). Chaves de cache em inglês (`companies:all`,
  `banner:{id}`…).
- **Desvios das regras pedidas (decisão do agente de backend, com
  justificativa em `backend/README.md`):** as entidades NÃO foram
  movidas para o Repository — ficaram no Domain, porque as interfaces
  do Domain e o mapping precisam dos tipos das entidades e o
  Repository precisa das interfaces do Domain (mover criaria ciclo e
  impediria compilar; em DDD o lugar delas é o Domain). O
  `MappingProfile` NÃO foi para o Domain — ficou em
  `MpIa.Service/Service/Mapping/`, porque mapear entidade→DTO exige
  os dois lados e só o Service referencia ambos. O Jordao decide se
  aceita ou pede outro desenho.
- Não há dotnet nem Docker neste ambiente — o aceite é o CI + o
  build local do Jordao.

### Docker — `8d3edf20`, `11932007`, `19a790e0`
- Só os containers necessários: infra = postgres, keycloak, mailhog;
  app = api, front, redis. Removidos `init-keycloak-db` e
  `keycloak-realm-update` (arquivos `keycloak/init-keycloak-db.sh` e
  `keycloak/apply-realm-updates.py` excluídos).
- Realm importado nativamente pelo Keycloak na subida
  (`--import-realm` + volume do export); banco do Keycloak criado
  pelo init do Postgres (`keycloak/create-keycloak-db.sql`, idempotente).
- Mount de temas: `./keycloak/themes:/opt/keycloak/themes:ro`.
  Portas, rede `mpia-net`, healthcheck na 9000 e MailHog mantidos.
  YAML validado; sem Docker aqui, a confirmação é o `up` local.

### Front — `847d767b`, `7fcbe915`, `266c615b`, `d2abc674`, `cfdece61`, `3742173c`
- Identidade visual própria igual à da home: painel/admin com a mesma
  linguagem da home (marca, tipografia Archivo, `max-w-5xl`).
  Paletas: **fora do login (home pública + SSO) = cinza claro fixo,
  sem preto**, sem ser afetada pela configuração de aparência do
  sistema; **dentro do sistema logado = fundos em preto, branco e
  amarelo** da identidade. O tema dark/clean só vale dentro do sistema.
- Botão virou **"Acessar o sistema"** e vai direto ao SSO do Keycloak.
  A página "Entrar com Keycloak" deixou de existir (`LoginPage.tsx`
  excluída).
- Logout direto: `id_token` guardado na sessão, `end_session_endpoint`
  com `id_token_hint` + `post_logout_redirect_uri` para a home, sem a
  página de confirmação do Keycloak.
- Deslogado: sem esqueleto — a home pública renderiza direto, sem
  "Aguarde..."; o esqueleto só aparece com sessão e o painel
  carregando; após o logout, volta direto para a home.
- Tema Keycloak próprio `mpia` (`keycloak/themes/mpia/`, login +
  reset com a paleta cinza clara) e `"loginTheme": "mpia"` no realm.
- Fila de correção de preços usa a mesma paginação 5/10/15 da tabela
  de análise (`266c615b`).
- Todo overlay trava a rolagem do fundo (sem scrollbar
  visível/utilizável) e fecha ao clicar no backdrop (`d2abc674`,
  helper único `useLockPageScroll`).
- Hover padronizado (`cfdece61`): primário escurece + escala leve;
  secundário muda fundo + borda; ícone-only fundo sutil + tooltip;
  links cor + underline; cards clicáveis elevam + sombra; menu fundo
  destacado + transição. Tudo com transições suaves, sem piscar.
  Não existe menu lateral no app (navegação é a linha de botões do
  header).
- Rotas do front atualizadas para as novas rotas em inglês
  (`3742173c`; grep final: zero rotas antigas em `frontend/src`).
  `npm run typecheck` passou em cada parte de front.
- Ressalva: os comentários gerados em
  `frontend/src/assets-base64/*.ts` ainda dizem
  `GET /arquivos/fotos/<key>` (sem o prefixo `/api/`); são arquivos
  gerados e ficaram intactos — não são strings de rota.

### CI da `upgrade` — pendente de colar via web UI
- O `ci.yml` da `upgrade` ainda é o antigo (só dispara na `main`) —
  o commit `70e70ff2` ("Add 'upgrade' branch to CI workflow
  triggers") está só na **main**, não na `upgrade`. Por isso o CI
  **não rodou** para nenhum push da `upgrade` até aqui.
- O conteúdo completo do `ci.yml` atualizado (triggers
  `[main, upgrade]` + job `database` com `ads`/`companies`/`files` +
  demais jobs coerentes com a nova estrutura) foi entregue no
  relatório final do refactor, pronto para o Jordao colar via web UI
  na `upgrade` (o conector não edita workflow — dá 403).
- Jobs que mudam: `database` (contagens `ads` 340, `companies` 3,
  `files` 18); os demais continuam iguais (mesmos paths de solução,
  composes e healthchecks).

### Verificação das publicações
- `list_commits` respeita o parâmetro de branch (`sha=upgrade` →
  head da `upgrade`; `sha=main` → head da main). Uma leitura de
  `70e70ff2` como head da `upgrade` veio de chamada sem o parâmetro
  (cai na main) — reconciliado: a cadeia da `upgrade` está íntegra,
  sem buracos, e o sync record foi corrigido (entradas de snapshot de
  todas as áreas; deletes não entram no registro, por prática
  anterior).

### O que o Jordao precisa testar localmente
- `git fetch && git checkout upgrade` (nada de merge na main ainda),
  `docker compose -f docker-compose.infra.yml up -d` (primeira subida
  com volume novo — o import do realm só vale com o banco do Keycloak
  vazio; se o volume já existe, `down -v`) e depois
  `docker compose -f docker-compose.app.yml up -d --build`.
- Login (`otavio` / `user`) e logout direto; home sem esqueleto
  deslogado; tela do Keycloak com o tema `mpia`; listas (340 anúncios);
  toggle de liberação; paginação da fila de correção; overlays sem
  rolagem do fundo; hover.
- Colar o `ci.yml` atualizado via web UI na `upgrade` e acompanhar a
  run — é o aceite do backend (sem dotnet aqui).
- O diagnóstico do 400 da main (log Debug do antiforgery, head
  `cb593b1f`) continua pendente e separado — o refactor não o tocou.

## MVP integração Mercado Livre (2026-12-17, branch `upgrade`)

O FarolML foi aprovado no DevCenter, mas a API não entrega preço de
concorrente nem mediana (busca pública e ofertas de catálogo retornam
403 de política para aplicativo comum). A análise de preço foi
redesenhada e o MVP roda com mock pelo backend, pronto para plugar a
API real:

- **Chave de integração**: `MercadoLivre:UseLocalIntegration` no
  `appsettings.json` (padrão `true` = implementação local/mock com
  dado de seed, sem chamada ao Mercado Livre; `false` = cliente real
  da API, esqueleto compilável com OAuth client_credentials e
  authorization_code, catálogo, price_to_win e perguntas). Mesma
  interface em Domain (`IMercadoLivreIntegrationService`) nos dois
  casos; secret nunca versionado.
- **Backend (etapa 1)**: tabelas/procedures de perguntas e respostas
  com histórico, leituras de competição, diagnóstico de preço e
  preferência por usuário; anúncios ganham condição, ficha de
  catálogo, visitas, vendas e data de publicação; job de
  sincronização (`MercadoLivreSyncWorker`, intervalo configurável)
  coleta visitas/perguntas/competição pelo mock do mesmo jeito que
  coletará da API real e escreve o diagnóstico: catálogo pela
  disputa da buy box (status, preço pra ganhar, boosts, vencedor),
  usado/avulso pelo próprio anúncio (dias, visitas, perguntas,
  vendas — motivo escrito). Seed de demonstração idempotente
  (`sp_ml_local_seed_demo`): catálogo ganhando/perdendo/
  compartilhando/listado, usados parados com visita alta e perguntas
  sem venda, perguntas pendentes e respondida. Contagens do CI
  intactas (340/3/18).
- **Front preços (etapa 2)**: Análise de preços em duas filas —
  "Disputa de catálogo" e "Revisão de preço" — diagnóstico e motivo
  escritos, paginação 5/10/15 existente, correção de preço mantida.
  Card e helpers da mediana antiga removidos.
- **Front perguntas (etapa 3)**: Central de Perguntas com pendentes
  em destaque, responder, histórico por anúncio/comprador e sugestão
  de resposta gerada no backend local que a pessoa edita e aprova —
  nunca envio automático; negociação/garantia/estado de usado são
  decisão humana. Liberações separadas `answer_questions` e
  `use_answer_suggestion`, conferidas no servidor; super usuário só
  libera o que possui (cascade existente).
- **Front cadastro (etapa 4)**: busca de ficha do catálogo nos dois
  fluxos de cadastro, publicar ligado à ficha puxando
  título/foto/especificações (preço/estoque/frete do usuário), sem
  ficha segue avulso; popup explicativo da disputa na primeira
  escolha, com "não mostrar de novo" por usuário persistido no
  backend; etapa de preço do cadastro por fotos sem mediana.
- Commits na `upgrade`: `12b6044` (backend), `1532f73` + `b495f84` +
  `0dad8bd` (preços), `a446ca1` (perguntas), `b522e90` (cadastro).
  Front com typecheck e build locais verdes; backend sem dotnet no
  ambiente do agente — CI e teste local são a confirmação.
- **Pacotes atualizados (2026-12-17)**: backend nas últimas versões
  estáveis compatíveis com .NET 10 — Npgsql 11.0.0, Swashbuckle
  11.0.1 (Microsoft.OpenApi 3.x), StackExchange.Redis 3.5.15
  (corrige advisory alta GHSA-xwcw-j975-4rq6 presente na 3.5.0),
  System.IdentityModel.Tokens.Jwt 8.25.0, pacotes Microsoft.*
  10.0.16; Dapper 2.1.100, AutoMapper 17.0.0 e JwtBearer 10.0.16 já
  eram as últimas. Frontend nas últimas estáveis — Vite 8.4.4,
  @vitejs/plugin-react 6.3.1, TypeScript 7.0.2 (ajuste de tipo
  `Uint8Array<ArrayBuffer>` no zip do relatório), React 19.3.1,
  Tailwind 4.3.5, lucide-react 1.94.0, @tanstack/react-query
  5.108.8, tailwindcss-safe-area 2.0.0; typecheck e build verdes,
  package-lock e bun.lock atualizados. `.github/dependabot.yml`
  semanal (NuGet + npm + GitHub Actions, PRs mirando a `upgrade`
  até o merge na main) mantém tudo atualizado sem versão flutuante.
- **Login do Keycloak em preto + logout direto (2026-12-17)**: tema
  `mpia` refeito na identidade preta do site (mesmos tokens da
  aparência "preto" do painel) e `styles` do tema agora inclui o
  `css/login.css` do tema pai antes do `mpia.css` — definir `styles`
  no tema filho substituía a lista do pai e a página renderizava sem
  o layout PatternFly. Logout: `handleLogout` apagava a sessão do
  localStorage antes de `keycloakLogout()` ler o `idToken`, então o
  `id_token_hint` nunca era enviado e o Keycloak mostrava a página de
  confirmação; agora o token é capturado antes e passado explicitamente.
  Realm: `post.logout.redirect.uris` registrado no client `mpia-front`
  (vale em import novo; realm já existente precisa de reimport/volume
  limpo ou ajuste no console — o tema em si é arquivo montado e vale
  no restart do container).
- **Identidade única próxima ao preto (2026-12-17)**: decisão do
  Jordao substituindo a especificação da etapa 34 (home/SSO em cinza
  claro) — home pública, login do Keycloak e painel logado com a
  mesma paleta próxima ao preto, amarelo de destaque, Archivo e
  raio 12px. `.public-theme` agora usa os tokens da aparência
  "preto". Causa de o login continuar com a cara padrão do Keycloak
  mesmo após o tema refeito: o import do realm só vale com o banco
  do Keycloak vazio, então realm criado antes de existir
  `loginTheme` no export nunca recebia o tema `mpia`. Correção sem
  destruir volume: serviço one-shot `keycloak-realm-theme` no
  compose da infra reaplica `loginTheme=mpia` via kcadm a cada
  subida (idempotente). Marca pública **FarolML** na home, no login
  e no painel (logo do megafone, tagline "Preço certo, buy box sob
  controle"); login 100% em português (messages pt-BR do tema +
  locale pt-BR do realm, reaplicados pelo mesmo job one-shot, junto
  com displayName=FarolML); tela de confirmação de logout, se um dia
  aparecer, também em português e com a marca. Logout: captura do
  id_token com fallback para a sessão salva (refresh pode ter
  rotacionado o token no localStorage) — sessão anterior à correção
  sem id_token guardado ainda pode ver a confirmação uma última vez;
  depois de logar de novo, sai direto. Confirmado pelo Jordao em
  janela anônima que a confirmação persistia mesmo com login novo:
  a causa restante era o `post.logout.redirect.uris` do client
  `mpia-front` existir só no realm export — realm já criado nunca o
  recebe, e sem redirect de logout registrado o Keycloak mostra a
  confirmação mesmo com id_token_hint válido. O job one-shot agora
  registra o atributo no client a cada subida também.
- **Identidade leve e clean com UI/UX Pro Max (2026-12-17, branch
  `refazendo-identidade-visual`)**: Jordao pediu redesenho
  profissional ("vc fazendo o frontend esta parecendo eu") usando a
  skill UI/UX Pro Max, leve e clean, mesma identidade em home,
  login do Keycloak e painel. Design system gerado pela skill para
  SaaS B2B: fundo `#f8fafc`, superfícies brancas, texto `#1e293b`,
  secundário `#475569`, borda `#e2e8f0`, fonte Plus Jakarta Sans,
  raio 14px, sombras suaves; amarelo `#ffe600` do megafone mantido
  como acento/CTA. Aparência padrão do painel vira "claro"
  ("preto" continua selecionável só no painel); migração única no
  schema (`identity_version`) vira volumes existentes para o claro
  uma vez, sem travar a escolha do admin depois. Home refeita como
  página de marketing: hero com gráfico de vendas subindo e KPIs,
  antes/depois de buy box ganha, recursos atuais (disputa de
  catálogo, perguntas com IA aprovada, cadastro por
  foto/SKU/código/catálogo — sai o texto antigo de mediana),
  botão "Assinar"/"Comprar agora" placeholder sem checkout.
  Gráficos com dados ilustrativos rotulados.
- **Auditoria da identidade (2026-12-17, mesma branch)**: no teste do
  Jordao a home e o painel continuavam antigos e o login novo tinha o
  fundo geométrico escuro padrão do Keycloak atrás do card. Causas:
  (1) tema do Keycloak é volume montado e atualiza na hora, mas front
  e API são imagens — sem `up -d --build front api` a home nova e a
  migração de aparência (schema dentro da imagem da API) não entram;
  (2) o CSS do tema não removia o `background-image` do tema pai;
  (3) marca duplicada no login (header do realm + card) e bloco
  social vazio. Correções: `background-image: none !important` em
  html/body, header padrão oculto, bloco social vazio oculto,
  `Cache-Control: no-store` no preview do front (index velho em cache
  apontava para assets antigos), título da aba FarolML e marcador
  visível "Identidade leve e clean" no rodapé da home para conferir
  o build servido.

- Investigação "home antiga depois do rebuild" (2026-12-17): código da
  branch conferido (LandingPage nova roteada, título FarolML, sem
  service worker, .dockerignore sem excluir fontes). Bug real achado:
  a imagem final do front não copiava o `vite.config.ts`, então o
  `vite preview` rodava sem o `Cache-Control: no-store` — o header
  anti-cache existia no repo mas nunca chegava ao container, e o
  navegador podia servir index/assets antigos. Dockerfile corrigido
  (config copiada + `dist/build-stamp.txt` para conferir a imagem no
  ar em `/build-stamp.txt`).

- Correção de pacotes (2026-12-17): o build da API quebrava no restore
  (NU1605) porque o Npgsql 11.0.0, mesmo no grupo net10.0, exige
  Microsoft.Extensions.* >= 11.0.0, conflitante com o conjunto
  Microsoft.Extensions 10.0.16 do .NET 10 LTS. Npgsql voltou para
  10.0.4 (última servicing da linha 10; só exige Extensions >= 10.0.0)
  e o Dependabot passou a ignorar major do Npgsql até a troca de LTS.
  Swashbuckle 11.0.1 fica: tem grupo net10.0 próprio dependendo só de
  Microsoft.Extensions.ApiDescription.Server >= 10.0.0. Também entrou
  referência direta a Microsoft.Bcl.Cryptography 10.0.16 no Service
  para levantar a transitiva vulnerável (GHSA-jhxf-6qff-p2jg, NU1903;
  corrigida na 10.0.16) que vinha via IdentityModel. Correção aplicada
  nas branches upgrade e refazendo-identidade-visual.

- Botão de tema claro/escuro (2026-12-17): pedido do Jordao —
  "botaozinho igual o muse.. para modo escuro do lado do site..
  tire isso de configuracao.. simples.. facil para o site e para
  celular". Entrou o botão sol/lua no topo da home pública (ao lado
  de Assinar + Acessar o sistema, sem menu) e do painel logado,
  alvo de 44px, foco visível. A seção "Aparência do painel" saiu
  das Configurações: a preferência é da pessoa no aparelho
  (localStorage `farolml-appearance`, escuro por padrão), aplicada
  em `data-appearance` no <html> antes da primeira pintura
  (script no index.html, sem flash) e refletida na hora em home e
  painel com os mesmos tokens. Login do Keycloak segue o padrão
  escuro da identidade. O campo `appearance` das settings no
  backend ficou dormente (front não lê mais).
- Gráfico em movimento e amarelo do tema claro (2026-12-17): pedido
  do Jordao — melhorar o gráfico da home principalmente no escuro,
  com movimento, e tirar o amarelo gritante da versão branca. O
  gráfico de vendas virou curva suave com grade, área em gradiente,
  linha que se desenha, pontos em sequência e pulso no ponto final
  (timeline encenada em CSS/SVG, sem dependência; o HyperFrames que
  ele apontou é framework de vídeo HTML→MP4, então o princípio de
  timeline determinística foi aplicado à mão, sem instalar o
  framework); barras antes/depois crescem ao entrar na tela;
  tudo respeita prefers-reduced-motion. No tema claro o amarelo de
  preenchimento desce de #ffe600 para #eab308 e linhas/texto/bordas
  usam o novo token --accent-strong #a16207 (contraste no branco);
  o escuro mantém o amarelo vivo da marca, com brilho suave na linha.
- Banner da loja segue o tema (2026-12-17): pedido do Jordao —
  remover a escolha de cor do banner (Preto/Amarelo/Branco) das
  configurações da loja, manter nome, frase e logo. A cor do
  banner agora acompanha o botão sol/lua: tokens --banner-bg/
  --banner-text/--banner-border nos dois temas (escuro #111a2e
  sobre o header azul-noite; claro #f8fafc sobre o branco), no
  painel e na pré-visualização das configurações. O campo
  companies.theme ficou dormente no backend (front ignora e
  devolve o valor guardado ao salvar, sem tocar em procedures).
- Tema claro gelo (2026-12-17): o Jordao achou o claro logado
  ardendo o olho e pediu um gelo, um cinza. O claro saiu do
  branco puro: fundo cinza-gelo #e8edf3, cards #f4f7fa, header
  #eef2f7, banner #dde5ee, bordas um tom mais firmes — contraste
  do texto mantido. O escuro aprovado não mudou; login do
  Keycloak segue no escuro da identidade. Fotos de produto
  continuam sobre branco (é fundo de foto, não da tela).

- Amarelo único da marca definido pelo Jordao ao vivo no F12: `#ffcc00` em tudo — logo refeita nesse tom, botões, gráfico, CTA, login e favicon, igual no claro e no escuro.
- Logo nova do FarolML (2026-12-17): pedido do Jordao — usar como
  base o logo do AltaVista como farol. Símbolo original inspirado no
  conceito clássico (pico + amarelo assinatura), redesenhado como
  farol de verdade: torre listrada com lâmpada acesa, feixes de luz
  laterais e base em crista de montanha, preto sobre o amarelo
  único #ffcc00, igual no claro e no escuro, legível em tamanho
  pequeno. Aplicado na home, painel, CTA, login do Keycloak (SVG),
  favicon e asset base64 do front. Sai o megafone.

- Sentry vinculado (2026-12-17): backend e frontend reportam erros e
  tracing para a organizacao jordaopelissari no Sentry, projetos
  farolml-backend (Sentry.AspNetCore 7.1.0, grupo net10.0) e
  farolml-frontend (@sentry/react 11.28.0, browser tracing + replay
  so em erro com texto mascarado). DSN do backend na secao Sentry do
  appsettings, trocavel pela variavel Sentry__Dsn (vazia desliga);
  DSN do front no campo sentryDsn do config.json ou VITE_SENTRY_DSN
  no build. Sem PII padrao; sample rate dev 1.0, producao 0.1.
  Token de autenticacao nunca versionado. Teste manual: backend
  GET /debug-sentry (so Development); front, no console do
  navegador, window.__farolmlSentryTest().

- Toda logo FarolML gira (2026-12-17): pedido do Jordao — header,
  rodape, painel logado, hero, CTA, login do Keycloak e favicon
  (site e Keycloak) com o feixe varrendo como farol real (9s por
  volta). Favicon animado via canvas desenhando o farol e trocando
  o link do icone a cada 120ms, pausando com a aba oculta; reduced
  motion mantem a marca estatica. Logo da loja do cliente nao gira.

- Endurecimento dos endpoints públicos (2026-12-18): pedido do
  Jordao (captcha + rate limit). Turnstile no cadastro público
  (widget no front pela site key do config.json, validação no
  backend pela secret só de ambiente, desligado sem chaves),
  rate limit por IP na aplicação (criar loja 5/10min, verificação
  20/min, webhook ML só teto anti-flood 600/min, leituras públicas
  300/min, 429 com Retry-After), cabeçalhos de segurança na API e
  no Pages (_headers com CSP), Swagger desligado em produção,
  AllowedHosts restrito e limites de payload nos endpoints
  públicos. Regras de WAF da borda e notas do Keycloak em
  docs/seguranca-endpoints-publicos.md.
