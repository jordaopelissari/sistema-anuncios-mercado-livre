# Gateway Mercado Pago (checkout, webhook e conciliação)

Código pronto e **desligado por padrão** (fail-closed). Sem as duas
flags e os segredos abaixo, nenhum checkout é criado, o webhook
responde 503 e o cadastro pago continua fechado — nenhuma chamada
real é feita ao Mercado Pago.

## Como funciona

1. Na tela de cadastro, o servidor primeiro verifica se já existe
   pagamento aprovado para aquele e-mail + plano. Se não existe e o
   gateway está liberado, `POST /api/v1/signup/payment-checkout`
   (com captcha) cria uma preferência do Checkout Pro do Mercado
   Pago pelo preço do plano (Básico R$ 49, Médio R$ 99, Completo
   R$ 199 por mês, configurável) e devolve a URL de checkout.
   Checkout aberto do mesmo e-mail/plano/valor é reaproveitado em
   vez de duplicado.
2. A preferência carrega `external_reference` própria
   (`farolml-<id do checkout>`), e-mail do pagador,
   `notification_url` do webhook e `back_urls` de sucesso,
   pendente e falha para a tela de cadastro (`?payment=...`).
   O rascunho do formulário fica no navegador para o retorno.
3. O Mercado Pago avisa em
   `POST /api/v1/payments/mercadopago/webhook`. O servidor valida a
   assinatura `x-signature` (HMAC-SHA256 do manifesto
   `id:<data.id>;request-id:<x-request-id>;ts:<ts>;` com o segredo
   do webhook, janela de 15 minutos) e **consulta o pagamento na
   API** (`GET /v1/payments/{id}`) — o corpo do webhook sozinho
   nunca libera nada.
4. Conciliação idempotente: a transação é gravada por
   `provider_payment_id` (repetir o webhook não duplica) e o
   checkout só vira `paid` com pagamento `approved`, moeda igual e
   valor maior ou igual ao do plano, amarrado pelo
   `external_reference` ao e-mail/plano do checkout. Pagamento de
   valor menor, outra moeda ou referência desconhecida fica
   registrado, mas não libera cadastro. Estorno/chargeback de um
   checkout ainda não usado volta ele para `pending`.
5. `POST /api/v1/signup/payment-verification` e a criação da loja
   só consideram pago um checkout `paid` e ainda não consumido
   daquele e-mail/plano. Se o webhook atrasar, a verificação
   consulta o Mercado Pago por `external_reference` (no máximo uma
   vez a cada 30 segundos por checkout) e concilia na hora.
   Depois que a loja nasce, o checkout é consumido e não libera
   outro cadastro.

Tabelas: `payment_checkouts`, `payment_transactions` e
`payment_webhook_events` (criadas pelo bootstrap idempotente de
`database/schema.sql` + `database/procedures.sql`).

## Variáveis (produção, `.env` da VPS — nunca no git nem no chat)

| Variável | Valor |
|---|---|
| `SIGNUP_PAYMENT_GATEWAY_ENABLED` | `false` até o teste final |
| `MERCADOPAGO_ENABLED` | `false` até o teste final |
| `MERCADOPAGO_ACCESS_TOKEN` | access token da aplicação (teste primeiro) |
| `MERCADOPAGO_WEBHOOK_SECRET` | segredo de assinatura do webhook |
| `MERCADOPAGO_NOTIFICATION_URL` | `https://api.farolml.com.br/api/v1/payments/mercadopago/webhook` |
| `MERCADOPAGO_SUCCESS_URL` | `https://www.farolml.com.br/?payment=success` |
| `MERCADOPAGO_PENDING_URL` | `https://www.farolml.com.br/?payment=pending` |
| `MERCADOPAGO_FAILURE_URL` | `https://www.farolml.com.br/?payment=failure` |
| `MERCADOPAGO_USE_SANDBOX_INIT_POINT` | `true` só com credenciais de teste, se precisar |
| `MERCADOPAGO_CHECKOUT_EXPIRES_MINUTES` | padrão `60` |
| `MERCADOPAGO_PLAN_PRICE_BASIC/MEDIUM/COMPLETE` | padrão `49`/`99`/`199` |

O gateway só é considerado pronto com as duas flags ligadas,
token, segredo e URLs HTTPS preenchidos; faltando qualquer peça,
tudo fica fechado (é o comportamento com os valores padrão).

## Checklist de ativação (quando for vender de verdade)

1. No painel de desenvolvedor do Mercado Pago, criar a aplicação,
   pegar as credenciais de **teste** e cadastrar o webhook de
   pagamentos apontando para a `MERCADOPAGO_NOTIFICATION_URL`,
   copiando o segredo de assinatura gerado.
2. Preencher token/segredo de teste no `.env` da VPS, ligar
   `MERCADOPAGO_ENABLED=true` e
   `SIGNUP_PAYMENT_GATEWAY_ENABLED=true` (e o cadastro público +
   ativação por e-mail, conforme `docs/email-resend.md`), recriar
   a API e comprar um plano com usuário/cartão de teste.
3. Conferir: retorno para a tela, webhook aceito, checkout `paid`
   em `payment_checkouts`, loja criada e checkout `consumed`.
   Repetir o webhook no painel não pode duplicar nada.
4. Trocar pelas credenciais de produção, desligar
   `SIGNUP_ALLOW_UNVERIFIED_PAYMENT` (se estava ligada em teste) e
   fazer uma compra real de valor baixo de ponta a ponta antes de
   anunciar.
5. Rotacionar token/segredo é trocar no `.env` e recriar a API; o
   segredo do webhook também precisa ser atualizado no painel.

## Limites conhecidos

- É cobrança única por checkout (primeiro mês). Renovação mensal
  automática (assinatura/preapproval do Mercado Pago), suspensão
  por inadimplência e reembolso pela tela ainda não existem —
  hoje a renovação é manual/comercial.
- O retorno `?payment=success` é só dica visual: quem libera é o
  pagamento aprovado consultado no servidor.
