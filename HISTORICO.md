# Histórico do projeto — Sistema de Anúncios Mercado Livre

Registro de tudo que foi feito, na ordem em que foi pedido. O projeto
é versionado no GitHub (repositório privado
`sistema-anuncios-mercado-livre`): cada etapa abaixo corresponde a um
commit — este arquivo é o índice legível desse histórico.

## O produto

Painel de anúncios para o Mercado Livre, nascido como cópia
modificável de um app existente, para a União Auto Peças. Front
React + TypeScript, backend C# (.NET 8), PostgreSQL e Keycloak, com
um mock TypeScript que fala o mesmo protocolo (`POST /actions`) da
API real — trocar mock ↔ real é só trocar a base URL no front.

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
