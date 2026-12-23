# Cadastro público, planos e formas de conexão

Jornada do cliente: compra o plano, cria a conta da loja, recebe um
e-mail para confirmar o endereço e criar a senha e entra. Sem vínculo
com o Mercado Livre não existe área logada: o usuário cai sempre na
tela de vínculo, e o servidor responde 403 (`ml_link_required`) em
todos os endpoints da loja, liberando só sessão, logout e os
endpoints de vínculo/status do Mercado Livre. Depois de vincular, a
sincronização inicial é obrigatória (`ml_sync_required`): o job roda
no Worker, sobrevive a fechar a página e, ao voltar, o usuário cai
de novo na tela de sincronização até ela concluir. Só então o painel
abre. Admin da plataforma não passa pelo gate; integração local/mock
também não.

Ao inativar uma conta, o admin é perguntado se quer remover também o
vínculo do Mercado Livre. Removendo, o vendedor fica liberado para
vincular em outra loja; se a conta for reativada depois, ela volta
para a tela de vínculo e sincronização obrigatória. Conta já
inativada que ainda guarda vínculo mostra o aviso e o botão de
remover o vínculo e liberar o vendedor.

**Despachar hoje**: o painel e o relatório de mesmo nome listam os
produtos de vendas pagas/concluídas ainda não despachadas, lidas do
Mercado Livre (`GET /api/v1/reports/dispatch-today`), com prazo de
postagem de hoje, atrasado ou sem prazo informado, quantidade, SKU,
pedido e comprador. O relatório exporta em PDF e Excel. Em
integração local a lista vem vazia e sinalizada, sem venda inventada.

**Status das vendas**: `GET /api/v1/reports/sales-status?store_id=...&days=30`
(days de 1 a 90) lista os itens de venda do período lidos do Mercado
Livre (`orders/search` do vendedor, até 200 pedidos, com `truncated`
quando o período tem mais), classificados em `cancelled`, `returned`
(substatus de envio com retorno), `not_delivered` ou o status do
pedido (ex.: `paid`), com resumo por categoria. Devolução aqui é o
retorno do envio; reclamação/claim de pós-venda ainda não é lida.
Em integração local a lista vem vazia e sinalizada.

Botão **Assinar** da home abre o cadastro público: nome da loja,
responsável, e-mail, forma de conexão e plano. Ao concluir, nasce a
loja (company) e o usuário principal (super) já com as liberações do
plano escolhido.

## Pagamento: gateway Mercado Pago pronto, desligado por padrão

Antes de criar a loja, o cadastro consulta
`POST /api/v1/signup/payment-verification` e o servidor re-verifica
antes de gravar. O gateway do Mercado Pago (Checkout Pro, webhook
com assinatura validada e conciliação idempotente) está
implementado atrás de `IPaymentVerificationService` — detalhe e
checklist de ativação em `docs/mercado-pago-gateway.md`. Ele nasce
**desligado** (fail-closed): sem as flags e segredos, nenhum
checkout é criado e só ambiente local ou
`SIGNUP_ALLOW_UNVERIFIED_PAYMENT=true` (teste) considera pago.
Com o gateway ligado, a tela manda o cliente para o checkout do
Mercado Pago e só libera a criação da loja com pagamento aprovado
consultado no servidor para aquele e-mail e plano; o checkout é
consumido quando a loja nasce.

Flags de produção, todas fail-closed por padrão:

- `SIGNUP_PUBLIC_ENABLED=true` abre a tela de cadastro.
- `SIGNUP_ALLOW_UNVERIFIED_PAYMENT=true` é só para teste controlado;
  nunca deixar ligada vendendo de verdade.
- `SIGNUP_PAYMENT_GATEWAY_ENABLED=true` + `MERCADOPAGO_ENABLED=true`
  só depois de preencher token/segredo, cadastrar o webhook e
  testar com credenciais de teste (ver o checklist do gateway).
- `SIGNUP_EMAIL_ACTIVATION_ENABLED=true` só depois de Resend
  verificado e e-mail de ativação testado de ponta a ponta.

`GET /api/v1/signup/options` expõe essa prontidão (incluindo
`payment_checkout_available`) para a tela não prometer uma jornada
que o servidor vai recusar.

## Planos = liberações iniciais do super usuário

| Plano | Libera |
|---|---|
| **Básico** | Cadastrar anúncios, puxar/importar anúncios do Mercado Livre, mudar preço, responder perguntas, relatórios, conectar a loja |
| **Médio** | Básico + disputa de catálogo/buy box (análise de preços), cadastro por código de barras/EAN, identidade visual e margem |
| **Completo** | Médio + tudo de IA: cadastro por foto, sugestão de resposta com IA, limites de foto/IA |

- O super só libera para a equipe dentro do plano (cascata existente;
  o servidor recusa liberação acima do teto do plano).
- Função fora do plano **aparece bloqueada** nas telas, com o selo do
  plano que libera e convite para subir — não some.
- O admin da plataforma vê o plano de cada loja e troca manualmente
  (tela da conta); trocar reaplica as liberações do plano no super.
- Lojas que já existiam nasceram no Completo para não perder função.
- Função futura com IA nasce só no Completo.

## Forma de conexão (ninguém obrigado a duplo fator)

No cadastro a pessoa escolhe como entra. A escolha fica fixa depois
do cadastro; Configurações mostra a forma atual em leitura.

- **E-mail e senha** → o formulário **não pede senha**. O Keycloak
  cria o super usuário sem credencial, com e-mail não verificado, e
  envia `execute-actions-email` com `VERIFY_EMAIL` +
  `UPDATE_PASSWORD` (link de 24 horas). Se o envio falhar, o usuário
  recém-criado é removido e a loja não nasce. Duplo fator opcional:
  **autenticador** (TOTP) ou **nenhum por enquanto**; TOTP escolhido
  entra como `CONFIGURE_TOTP` no primeiro acesso.
- **E-mail de conta Google** → oferece **Entrar com Google** (SSO),
  quando ligado. A conta da loja nasce sem senha; o login Google é
  vinculado pelo mesmo e-mail, sem duplicar conta.

Sem `SIGNUP_EMAIL_ACTIVATION_ENABLED=true`, cadastro com senha é
recusado antes de criar loja ou usuário: cliente pago não pode ficar
preso sem receber o link de senha.

## Ligar o Google de verdade

O botão "Entrar com Google" só aparece com as variáveis definidas —
sem elas, nada quebra e o login segue e-mail e senha.

1. No Google Cloud Console, criar projeto FarolML, configurar a
   tela de consentimento OAuth (Externo, nome FarolML, domínio
   `farolml.com.br`, publicar) e criar um **OAuth client (Web)**:
   - Origens JavaScript autorizadas: `https://www.farolml.com.br`
     e `https://auth.farolml.com.br`
   - Redirect URI autorizada:
     `https://auth.farolml.com.br/realms/MP-IA/broker/google/endpoint`
     (local: `http://localhost:8080/realms/MP-IA/broker/google/endpoint`)
2. Definir no ambiente (`.env` ao lado do compose, fora do git):
   - `GOOGLE_CLIENT_ID` e `GOOGLE_CLIENT_SECRET` — o job
     `keycloak-realm-theme` cria/atualiza o identity provider
     `google` no realm a cada subida da infra, com vínculo
     automático pelo e-mail verificado.
   - As mesmas variáveis alimentam a API (`Auth__Google__ClientId`),
     que só usa o client id para saber se oferece o botão no
     cadastro. O segredo nunca vai para o git nem para o front.
3. TOTP e passkey já vêm habilitados no realm (políticas aplicadas
   pelo mesmo job); são sempre opcionais para o usuário.

## Endpoints

- `GET /api/v1/signup/options` — se o SSO Google está ligado.
- `POST /api/v1/signup/payment-verification` — pagamento aprovado?
- `POST /api/v1/signup/payment-checkout` — cria o checkout do plano.
- `POST /api/v1/payments/mercadopago/webhook` — webhook assinado.
- `POST /api/v1/signup` — cria loja + super usuário.
- `PATCH /api/v1/companies/{id}/plan` — troca de plano (só admin).
- `PATCH /api/v1/companies/{id}/users/{username}/connection` — forma de
  conexão do próprio usuário.
