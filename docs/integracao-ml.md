# Integração real com o Mercado Livre — plano e estado

Documento direto e técnico da integração do FarolML com a API do
Mercado Livre. O que está implementado, como funciona, o que é
esqueleto e o que depende do Jordao (domínio, credenciais, QA com
lojas de verdade).

## Princípios (não negociáveis)

- **Um aplicativo FarolML para todas as lojas.** Cada loja só autoriza
  a própria conta; o token fica por company, no backend, criptografado.
  Token nunca vai ao front, nunca é versionado.
- **Sem preço de concorrente.** Busca pública e ofertas de catálogo
  respondem 403 de política para aplicativo comum. Os sinais oficiais
  são: anúncios da própria loja, sugestão de preço do ML,
  `price_to_win` em catálogo e perguntas de compradores. Nada aqui é
  desenhado sobre mediana de concorrente.
- **Sem flood.** Toda chamada passa pelo limitador por loja que já
  existia (2 req/s e 2 simultâneas por company, 4 simultâneas no
  global, fila com espera, 429 com `Retry-After`). O limite do ML é
  por Client ID, compartilhado entre todas as lojas: uma loja não pode
  derrubar as outras.
- **Mock fora do caminho principal.** `MercadoLivre:UseLocalIntegration`
  continua existindo para desenvolvimento local (padrão `true` no dev).
  Produção é `false`: nesse modo nenhum seed demo roda e publicar sem
  loja conectada é recusado com mensagem clara, em vez de fingir um MLB.

## Arquitetura

```
Comprador/ML ──webhook──▶ POST /api/ml/webhook (público, 200 rápido)
                              │ grava deduplicado em ml_webhook_events
                              ▼
                         worker (15s) ──▶ processa por company isolada
                              │            relê o dado da API (não confia
                              │            no payload), retry/backoff,
                              │            dead-letter após 5 tentativas
Polling/reconciliação (10 min, escalonado entre lojas)
                              └──▶ anúncios/métricas/perguntas/price_to_win
                                   + diagnóstico de preço
Painel ──▶ API ──▶ IMercadoLivreIntegrationService (mock ou real)
                              └──▶ limitador por loja ──▶ api.mercadolibre.com
```

- **Webhook é reação rápida; polling é fonte de verdade.** Webhook
  avisa "mudou"; o dado é sempre relido da API com o token da loja.
  Se um webhook se perde (ML não entrega, API fora do ar), a
  reconciliação de 10 minutos recolhe. `missed_feeds` do ML não foi
  implementado: a reconciliação cobre o mesmo buraco sem depender de
  mais um endpoint; reavaliar se o volume de lojas crescer.
- **Intervalos:** webhook processado a cada 15s
  (`MercadoLivre:WebhookPollSeconds`); reconciliação a cada 10 min
  (`MercadoLivre:SyncIntervalMinutes`), escalonada entre as lojas
  conectadas (intervalo ÷ nº de lojas) para não estourar a cota
  compartilhada do Client ID no mesmo segundo.
- **Isolamento:** sync, webhook e importação tratam cada company
  separada. Token morto, 429 ou anúncio quebrado de uma loja vira
  erro registrado dela (`ml_connections.last_error`, dead-letter),
  nunca para as outras. Dentro da loja, um anúncio quebrado não para
  o resto do sync.
- **Idempotência:** webhook deduplicado pelo id do evento
  (`ml_webhook_events.event_id` único); anúncio importado/sincronizado
  com upsert por `(company_id, ml_id)`; pergunta com upsert pelo id do
  ML. Reprocessar qualquer coisa é seguro.

## Conexão da loja (OAuth)

1. Super usuário da loja, com a liberação **"Conectar o Mercado
   Livre"** (`can_connect_mercado_livre`, dada pelo admin da
   plataforma), clica em Configurações → Mercado Livre → Conectar.
2. Backend devolve a URL de autorização com **state assinado**
   (HMAC-SHA256: `company_id + username + nonce + expiração de 15 min`).
   O navegador vai para a página do ML; a senha da conta nunca passa
   pelo FarolML.
3. ML redireciona para `GET /api/ml/callback?code&state`. O backend
   valida o state, troca o code por tokens
   (`grant_type=authorization_code`), lê `GET /users/me` e grava em
   `ml_connections`: `ml_user_id`, nickname, escopos, status e o
   **refresh token criptografado com AES-GCM** (chave por variável de
   ambiente `MercadoLivre__TokenEncryptionKey`, base64 de 32 bytes;
   assinatura do state derivada dela ou de
   `MercadoLivre__StateSigningKey`).
4. **Um `ml_user_id` por company e vice-versa** (índices únicos).
   Conectar a mesma conta do ML em outra loja é recusado.
5. O navegador volta para `MercadoLivre:FrontendReturnUrl`
   (`?ml=conectado` ou `?ml=erro&motivo=...`) e a importação inicial
   começa em segundo plano.
6. **Desconectar apaga a linha inteira** — nenhum token fica para trás.
   Os anúncios já importados continuam no painel.

Token do vendedor (`MercadoLivreTokenService`):

- Access token só em memória, cache por company, folga de 5 min antes
  do vencimento (~6h). Nunca gravado, nunca ao front.
- Renovação **serializada por company** (lock): duas chamadas
  simultâneas não renovam duas vezes. Isso importa porque o ML gira o
  refresh token a cada uso — gravar o novo faz parte da renovação, e
  uma corrida queimaria o refresh e derrubaria a loja.
- `invalid_grant` = refresh morto (revogado/expirado): conexão vira
  `needs_reconnect`, a tela pede reconexão, sem retry.
- 401 numa chamada: descarta o access token em cache, renova e tenta
  **uma** vez. 403 é política/escopo: falha com mensagem clara, sem
  retry. 429: espera `Retry-After`/backoff com jitter, no máximo
  `MaxRetriesOnRateLimit` vezes.

## Importação inicial

Ao conectar (e no botão "Importar anúncios agora"):

- `GET /users/{id}/items/search?search_type=scan&limit=100` com
  `scroll_id` — passa do teto de offset sem paginar na mão.
- Multiget `GET /items/bulk?ids=` de 20 em 20 (teto da API; o
  antigo `GET /items?ids=` responde 410), cada lote pelo limitador
  da loja; páginas/lotes internos espaçados na taxa por loja. Se o
  lote responder 404/410, lê anúncio por anúncio
  (`GET /items/{id}`, 404/410 = anúncio ausente). A listagem scan
  também cai para paginação por offset se responder 404/410, e uma
  falha na leitura de anúncios não bloqueia a reconciliação de
  perguntas do sync manual.
- Upsert idempotente por `(company_id, ml_id)`
  (`sp_ml_ad_upsert`): título, preço, estoque, SKU, condição,
  catálogo e estágio (active→publicado, paused→pausado, resto→
  finalizado). Campos locais (foto do painel, notas, identidade) não
  são apagados.
- Andamento em `ml_import_jobs`, consultável na tela de conexão
  (rodando x de y, concluído, erro). Uma importação por loja por vez.

## Webhook

- `POST /api/ml/webhook` público, sem antiforgery, responde 200
  rápido. O ML não assina o webhook: a defesa é **não confiar no
  conteúdo** — só `topic`/`resource`/`user_id` são lidos e o dado de
  verdade é relido da API com o token da loja.
- Roteamento: `user_id` → `ml_connections` → company/token. Vendedor
  sem loja conectada é ignorado sem erro (webhook antigo).
- Tópicos tratados: `items`, `catalog_item_competition`/
  `item_competition`, `prices`/`items_prices` (relê o anúncio),
  `questions` (relê a pergunta; importa o anúncio antes se preciso),
  `orders`/`orders_v2` (hoje só marca movimento; a reconciliação
  recolhe vendas/estoque — TODO ler o pedido e baixar na hora),
  `messages`/`messages.created`/`messages.read` (pós-venda: relê as
  não lidas e as conversas afetadas com o token da loja).
  Tópico sem tratamento conclui sem erro, para a assinatura ampla do
  DevCenter não encher a fila.
- Retry com backoff exponencial (2, 4, 8… min, teto 60) e
  dead-letter (`status='dead'`) após `WebhookMaxAttempts` (5).

## Publicação, perguntas e preço

- Publicar/atualizar: `POST /items` (novo) ou `PUT /items/{id}`
  (preço/estoque/título/status), descrição em chamada separada
  (`PUT /items/{id}/description`), como a API exige. Pausar:
  `PUT /items/{id}` com `status=paused`. Validações existentes
  mantidas (preço > 0, estoque ≥ 1) antes de qualquer chamada.
  Correção de preço da fila usa o mesmo caminho.
  - **Esqueleto:** anúncio novo vai com o mínimo que a API aceita
    (categoria padrão configurável `MercadoLivre:DefaultCategoryId`,
    tipo de anúncio `ListingTypeId`, sem fotos com URL pública nem
    frete detalhado). Categoria/frete/fotos reais dependem do
    cadastro completo da loja — próximo passo, com erro do ML
    voltando claro para a tela enquanto isso.
- Perguntas: polling `GET /my/received_questions/search` com
  `status=UNANSWERED` e `status=ANSWERED` (reconcilia resposta já
  enviada que ainda consta pendente no painel) + webhook; responder
  `POST /answers` com o token do vendedor, sempre com aprovação
  humana (a sugestão de IA continua só sugerindo). Antes de enviar,
  relê a pergunta e não reenvia se já estiver respondida; o upsert
  nunca rebaixa `answered` para `pending`. A resposta aprovada entra
  no outbox: a tela só confirma envio após o ML aceitar (corpo vazio
  de sucesso é aceito; recusa com pergunta já respondida no ML
  reconcilia localmente). Enquanto envia/falha, o card mostra
  `answer_sync_status`/`answer_sync_message`; o sync grava também o
  texto da resposta vindo do ML (`answer.text`) quando ainda não há
  resposta local.
- `price_to_win`: `GET /items/{id}/price_to_win?version=v2` com token
  do vendedor, na reconciliação dos anúncios de catálogo.
- Sugestão de preço: `GET /suggestions/items/{id}/details`; 404/403
  significa "sem sugestão" (normal), não erro de sync.
- Métricas: vendas do próprio item (`sold_quantity`), visitas de
  `GET /items/{id}/visits` (falha de visitas não derruba o anúncio).
- Busca de fichas de catálogo: `GET /products/search` com token do
  aplicativo (`client_credentials`), mesma regra de palavra com 3+
  letras e página limitada do mock.

## Configuração

Variáveis de ambiente (nunca versionar segredo):

| Variável | Para quê |
|---|---|
| `MercadoLivre__UseLocalIntegration` | `true` = mock de dev (padrão); `false` = produção real |
| `MercadoLivre__ClientId` | Client ID do app FarolML |
| `MercadoLivre__ClientSecret` | Secret do app (só ambiente) |
| `MercadoLivre__TokenEncryptionKey` | Base64 de 32 bytes p/ AES-GCM do refresh token |
| `MercadoLivre__StateSigningKey` | Opcional; sem ela, deriva da chave acima |
| `MercadoLivre__RedirectUri` | Callback cadastrado no DevCenter |
| `MercadoLivre__FrontendReturnUrl` | Para onde o callback devolve o navegador |
| `MercadoLivre__ApiBaseUrl` / `AuthBaseUrl` | QA com mock local do ML |

Gerar a chave de criptografia (uma vez, guardar no cofre de segredos
do ambiente; trocar a chave invalida os tokens gravados e exige
reconectar as lojas):

```bash
openssl rand -base64 32
```

## QA — simular 2 lojas

Pré-requisitos: ambiente com `UseLocalIntegration=false`, credenciais
do app FarolML por variável de ambiente, domínio público HTTPS para
callback e webhook (ver pendências), duas contas vendedoras de teste
do ML (usuários de teste criados pela API do ML com o token do app, ou
duas contas reais do Jordao) e duas companies no FarolML, cada super
usuário com a liberação "Conectar o Mercado Livre".

Checklist ponta a ponta:

1. **Conexão loja A:** conectar pela tela → autorizar no ML → volta
   `?ml=conectado`, status mostra nickname e "conectado por".
2. **Importação A:** andamento na tela até concluir; anúncios da
   conta aparecem no painel com MLB, preço, estoque e estágio certos;
   importar de novo não duplica nada.
3. **Conexão loja B** com a outra conta: dados não se misturam;
   tentar conectar a conta A na loja B é recusado.
4. **Webhook:** alterar preço/título de um anúncio direto no ML →
   em até ~1 min o painel reflete (webhook + processamento).
   Pergunta nova de comprador aparece na Central de Perguntas.
5. **Polling:** derrubar o webhook (ou pausar o worker de webhook) e
   mudar algo no ML → a reconciliação de 10 min recolhe.
6. **Publicar:** anúncio novo do painel (preço > 0, estoque ≥ 1) →
   aparece no ML; pausar no painel pausa no ML; correção de preço
   da fila atualiza no ML.
7. **Pergunta:** responder pela Central (com e sem sugestão de IA) →
   resposta pública no ML, histórico gravado.
8. **price_to_win:** anúncio de catálogo mostra disputa real na fila
   de preços após a reconciliação.
9. **Erros:** revogar o acesso no ML → status vira "reconectar" sem
   derrubar a outra loja; desconectar apaga o token e para o sync
   daquela loja; usuário sem a liberação não conecta (403).
10. **Limite:** importar loja grande observando os logs — sem rajada,
    sem 429 em sequência, outra loja continua sincronizando.

Testes locais sem rede (contrato): payloads de webhook de exemplo
(`items`, `questions`, duplicado, vendedor desconhecido, payload
ilegível) exercitados contra o receiver + fila em Postgres local;
OAuth/importação/publicação contra um mock HTTP local da API do ML
(`ApiBaseUrl`/`AuthBaseUrl` apontando para o mock). Evidências da
rodada local ficam fora do repo (pasta de QA do Jordao).

## Chat pós-venda

- Tela própria **Pós-venda**, separada das Perguntas pré-venda, com
  badge de não lidas, busca por comprador/pedido/produto, contexto do
  pedido/envio e link para Despachar hoje. Permissão reutilizada:
  `CanAnswerQuestions` (a mesma liberação de responder perguntas) —
  criar permissão nova exigiria migração ampla em planos, teto do
  plano, signup, seed e telas de liberações; se o pós-venda virar
  produto à parte, separar depois com migração própria.
- Descoberta de conversas: na reconciliação, pedidos pagos dos
  últimos 60 dias (`GET /orders/search`) viram conversas por
  `pack_id` (sem pack, `pack_id = order_id`), e
  `GET /messages/unread?tag=post_sale&role=seller` aponta as não
  lidas. Webhook de mensagens dispara a mesma releitura de não
  lidas; abrir/atualizar uma conversa relê
  `GET /messages/packs/{pack_id}/sellers/{seller_id}?tag=post_sale`.
  Mensagens deduplicam por `(company_id, ml_message_id)`.
- Envio só por clique humano revisado: a mensagem nasce local
  `queued`, entra no outbox (`send_post_sale_message`) e só vira
  `sent` após o ML aceitar
  `POST /messages/packs/{pack_id}/sellers/{seller_id}?tag=post_sale`
  com `{from:{user_id}, to:{user_id}, text}`. Estados na tela:
  na fila/enviando/enviada/falhou, com motivo acionável (403 =
  Comunicações escrita/reconectar; 429 = limite, retry automático) e
  botão Reenviar quando o outbox desiste.
- Limite de 350 caracteres e moderação: link, e-mail e rede social
  são barrados antes de enfileirar, com aviso na tela (telefone
  também é moderado pelo ML; o aviso cobre, sem barrar código de
  peça só de dígitos).
- Destinatário (`to.user_id`): o remetente da última mensagem
  recebida da conversa — com a intermediação por agente de IA do ML
  (Brasil/Chile, 2026), quem escreve pode ser o agente, não o
  comprador; responder para o comprador nesse caso pode ser recusado
  ou cair na conversa errada. Sem mensagem recebida, o destinatário
  é o comprador do pedido. A direção gravada distingue
  comprador/vendedor/agente (remetente que não é nenhum dos dois).
- Não validado contra o ML real ainda: shape exato de
  `/messages/unread`, do POST de envio e do webhook de mensagens
  (parsing é defensivo e erro volta honesto para a tela, sem marcar
  enviada). Marcar como lida é só local por enquanto (não chama o ML
  para não esconder não-lida lá). Anexos recebidos aparecem como
  aviso para abrir no ML; envio de anexo não implementado.

## Pendências do Jordao

1. **Domínio público HTTPS** da API. Com ele, numa **edição só** do
   DevCenter (salvar reenvia o app para revisão — não mexer antes):
   redirect URI → `https://<dominio>/api/ml/callback`, webhook →
   `https://<dominio>/api/ml/webhook`, e a logo do app. Hoje o
   redirect é `https://httpbin.org/post` e o webhook é um
   webhook.site temporário: conectar loja de verdade só depois disso.
2. **Credenciais no ambiente de produção:** Client ID, secret (só por
   variável de ambiente) e a chave de criptografia gerada e guardada.
3. **Duas contas para o QA** acima (usuários de teste do ML ou contas
   próprias) e a decisão de categoria/frete/fotos para publicação de
   anúncio novo sair do esqueleto.
4. Liberar "Conectar o Mercado Livre" para o super usuário de cada
   loja que for conectar (admin da plataforma → usuários/liberações).

## O que é esqueleto (declarado)

- Publicação de anúncio novo sem categoria real/frete/fotos públicas.
- Webhook de pedidos não baixa estoque/vendas na hora (reconciliação
  cobre em até 10 min).
- `missed_feeds` não implementado (reconciliação cobre).
- Visitas: endpoint pode variar por tipo de anúncio; falha mantém o
  último valor conhecido em vez de zerar.
