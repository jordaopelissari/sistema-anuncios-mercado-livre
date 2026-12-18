# Cadastro público, planos e formas de conexão

Botão **Assinar** da home abre o cadastro público: nome da loja,
responsável, e-mail, forma de conexão e plano. Ao concluir, nasce a
loja (company) e o usuário principal (super) já com as liberações do
plano escolhido.

## Pagamento: gancho pronto, cobrança depois

Antes de criar a loja, o cadastro consulta
`POST /api/v1/signup/payment-verification`. Hoje a implementação
(`AlwaysPaidPaymentVerificationService`, atrás de
`IPaymentVerificationService`) **sempre entende como pago e devolve o
e-mail cadastrado** — decisão do Jordao em 2026-12-17 para o fluxo
funcionar inteiro antes do gateway. Quando o pagamento real entrar,
troca-se só essa implementação (checkout/webhook do gateway): o
contrato continua "devolve o e-mail pago", e o cadastro só cria a
loja com o e-mail que a verificação devolver.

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

No cadastro a pessoa escolhe como entra, e pode trocar depois em
**Configurações → Plano e forma de conexão**:

- **E-mail de conta Google** → oferece **Entrar com Google** (SSO).
  A conta da loja nasce sem senha; o login Google é vinculado pelo
  mesmo e-mail, sem duplicar conta.
- **E-mail e senha** + duplo fator à escolha: **Google
  Authenticator** (TOTP), **biometria/passkey** (WebAuthn — digital
  ou rosto do aparelho) ou **nenhum por enquanto**. A escolha fica
  registrada e o autenticador/biometria é ligado no primeiro acesso,
  na tela segura de login.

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
- `POST /api/v1/signup/payment-verification` — gancho de pagamento.
- `POST /api/v1/signup` — cria loja + super usuário.
- `PATCH /api/v1/companies/{id}/plan` — troca de plano (só admin).
- `PATCH /api/v1/companies/{id}/users/{username}/connection` — forma de
  conexão do próprio usuário.
