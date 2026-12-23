# Segurança dos endpoints públicos

Pedido do Jordao em 2026-12-18: captcha e rate limit nos endpoints
públicos, para a API aberta em `api.farolml.com.br` não virar porta
de robô. O desenho tem três camadas — borda da Cloudflare, aplicação
e Keycloak — e nenhuma delas sozinha é a defesa.

## O que é público (e o que não é)

| Superfície | Quem chama | Proteção |
| --- | --- | --- |
| `POST /api/v1/signup` (criar loja) | navegador, sem login | Turnstile + rate limit 5/10min por IP + payload ≤ 16 KB |
| `POST /api/v1/signup/payment-verification` | navegador, sem login | rate limit 20/min por IP + payload ≤ 16 KB |
| `GET /api/v1/signup/options`, `/api/v1/files/*`, `/health`, `/api/v1/antiforgery/token` | navegador | rate limit 300/min por IP |
| `POST /api/ml/webhook` | Mercado Livre | teto anti-flood 600/min por IP + payload ≤ 1 MB; conteúdo nunca é confiado (relê da API) |
| `GET /api/ml/callback` | navegador voltando do ML | `state` assinado + rate limit de leitura |
| `POST /api/v1/auth/login` (legado, desligado) | ninguém em produção | 410 sem a flag; com a flag, Turnstile + 10/min |
| Todo o resto de `/api/v1/*` | navegador logado | Bearer do Keycloak + antiforgery nas escritas |
| `auth.farolml.com.br` | navegador | Keycloak: brute-force protection ligada no realm |
| `ssh.farolml.com.br` | GitHub Actions | Cloudflare Access com service token |
| Postgres/Redis | só a rede interna do Docker | sem hostname, sem porta pública |

O captcha vai **só na criação da loja**, não na verificação de
pagamento: o token do Turnstile é de uso único, e as duas chamadas
acontecem em sequência no mesmo cadastro. A verificação fica coberta
pelo rate limit.

## 1. Turnstile (captcha) — o que ligar

1. Painel da Cloudflare → **Turnstile** → Add widget, nome
   `farolml-cadastro`, domínio `farolml.com.br` (e `www` se usar).
   Modo **Managed** (invisível para quase todo mundo).
2. A **site key** (pública) vai no front: campo `turnstileSiteKey`
   do `config.json` servido pelo Pages (ou variável de build
   `VITE_TURNSTILE_SITE_KEY`). Sem ela, o widget nem aparece.
3. A **secret key** vai só no `.env` da VPS:
   `TURNSTILE_SECRET_KEY=...` (o compose de produção repassa como
   `Security__Turnstile__SecretKey`). Nunca no git, nunca no chat.
4. **Ligue as duas juntas.** Secret sem site key = cadastro
   recusando todo mundo; site key sem secret = widget enfeitando,
   backend aceitando tudo. Vazia dos dois lados = dev como hoje.

Com a secret ligada, o backend valida o token na API da Cloudflare
e **falha fechado**: token ausente/inválido ou Cloudflare
inacessível recusam o cadastro com mensagem clara de tentar de novo.

## 2. Rate limit na aplicação — já ligado

Políticas por IP no backend (429 com `Retry-After` e mensagem em
português), padrões na tabela acima. Ajuste por ambiente, sem
rebuild:

```
Security__RateLimit__public-signup-create__PermitLimit=5
Security__RateLimit__public-signup-create__WindowSeconds=600
Security__RateLimit__Enabled=true
```

Políticas: `public-signup-create`, `public-signup-payment`,
`public-legacy-login`, `public-ml-webhook`, `public-read`.
`Enabled=false` desliga tudo (só dev). **Não aperte o webhook**: o
Mercado Livre entrega de IPs compartilhados, entrega recusada
re-tenta e pode desativar o tópico para a aplicação inteira.

Atrás do túnel, o IP do cliente vem do `CF-Connecting-IP`
(`Security__TrustCloudflareIpHeader=true` no compose de produção —
o túnel é a única entrada, então o cabeçalho é confiável). Em dev
direto ele é ignorado, porque qualquer um forjaria o IP.

Não confundir com o limitador de chamadas **ao** Mercado Livre por
loja (2 req/s etc.), que continua existindo e é outra coisa.

## 3. Regras na borda da Cloudflare — criar no painel

A aplicação já limita, mas a borda barra antes de chegar na VPS.
No domínio `farolml.com.br` → **Security → WAF → Rate limiting
rules** (o plano grátis tem 1 regra; priorize a primeira):

1. **Cadastro** (a que importa): se
   `http.host eq "api.farolml.com.br" and http.request.uri.path eq "/api/v1/signup" and http.request.method eq "POST"`,
   mais de **5 requisições em 10 minutos** por IP → **Block**
   (ou Managed Challenge, se preferir não bloquear de cara).
2. Se tiver plano pago, some: `auth.farolml.com.br` nos caminhos de
   login/reset (`/realms/MP-IA/login-actions/*`), 20/min por IP →
   Managed Challenge. **Nunca** crie regra apertada para
   `/api/ml/webhook`.

E em **Security → Bots**: deixe o Bot Fight Mode ligado (grátis).
Em **SSL/TLS → Edge Certificates**: Always Use HTTPS ligado e HSTS
ligado (o front e a API já mandam o cabeçalho; a borda reforça).

## 4. Login e reset no Keycloak

O Keycloak não tem Turnstile nativo — captcha nele é reCAPTCHA, e
só no fluxo de **registro** (que está desligado: cadastro é pela
nossa tela, com Turnstile validado no servidor). Na etapa 2 do
refactor o tema `mpia` ganhou o widget Turnstile no login, no reset
de senha e no cadastro do Keycloak (`js/mpia-turnstile.js`, mesma
site key pública do `config.json`, só nos hostnames de produção):
o botão de enviar só libera com o token, e se a Cloudflare não
responder em 15s o formulário libera (fail-open) para nunca travar
o login. O job `keycloak-realm-theme` libera
`challenges.cloudflare.com` na CSP do realm quando
`TURNSTILE_SECRET_KEY` está no ambiente. **Limite honesto:** sem um
authenticator customizado (SPI) o Keycloak não valida o token no
servidor — o widget barra bot de navegador, mas um POST direto ao
formulário não passa por ele. Validação server-side de verdade =
SPI de Turnstile ou Managed Challenge da Cloudflare na frente do
`auth.`; decisão separada. Inclua `auth.farolml.com.br` nos
hostnames do widget na Cloudflare, senão o widget não carrega.
O que já protege:

- **Brute-force protection ligada no realm** (`bruteForceProtected`):
  conta trava temporariamente após tentativas erradas seguidas.
- Reset de senha por e-mail (Resend) com link de uso único e prazo.
- A regra de WAF do item 3 sobre `auth.farolml.com.br`, se houver
  plano pago.
- Duplo fator à escolha do usuário (TOTP/passkey) e SSO Google,
  que herda a proteção do Google.

Se um dia o login virar alvo, o próximo passo continua sendo o SPI
de Turnstile no Keycloak ou Managed Challenge da Cloudflare na
frente do `auth.` — decisão separada, com o tema `mpia` testado.

## 5. Cabeçalhos, CORS e payload

- **API**: `nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy:
  no-referrer`, `Permissions-Policy` fechada, HSTS quando HTTPS,
  `Cache-Control: no-store` em `/api/*` (menos `/api/v1/files`, público
  de propósito) e sem banner `Server: Kestrel`.
- **Front (Pages)**: `frontend/public/_headers` com os mesmos
  cabeçalhos + CSP fechada (só a própria origem, API, auth,
  Turnstile e Sentry). O script de tema virou arquivo externo
  (`theme-init.js`) para a CSP recusar script inline. Se um dia o
  front chamar outro domínio, a CSP precisa ser aberta de propósito
  — o console do navegador mostra o bloqueio.
- **CORS**: produção só aceita `https://farolml.com.br` e
  `https://www.farolml.com.br` (compose de produção). Prévia de PR
  do Pages (`*.pages.dev`) **não** chama a API de produção — de
  propósito; prévia testa visual, não dado real.
- **Payload**: cadastro/verificação ≤ 16 KB, login legado ≤ 8 KB,
  webhook ≤ 1 MB. Upload de foto autenticado não foi apertado.
- **Swagger**: desligado em produção (`Security__ExposeSwagger=false`
  no compose); em dev continua em `/swagger`. A raiz da API em
  produção responde um JSON mínimo, sem mapa da superfície.
- **AllowedHosts**: produção só `api.farolml.com.br;localhost;127.0.0.1`
  (localhost é o health check do deploy).

## Variáveis (resumo)

| Variável | Onde | Efeito |
| --- | --- | --- |
| `TURNSTILE_SECRET_KEY` | `.env` da VPS | liga o captcha no backend |
| `turnstileSiteKey` | `config.json` do front (Pages) | mostra o widget |
| `Security__RateLimit__*` | ambiente da API | ajusta limites por IP |
| `Security__ExposeSwagger` | ambiente da API | Swagger fora de dev (padrão: não) |

Nenhuma chave versionada. Sem as variáveis, dev local segue igual.


## Etapa 1 do refactor (branch `refactor`)

- Rotas versionadas em `/api/v1/*`; o front migrou junto. Aliases
  legados mantidos de propósito: `GET /health` (health check do
  deploy, resposta só `{"ok":true}`), `GET /antiforgery/token` e
  `/api/ml/callback` + `/api/ml/webhook` (URLs registradas no
  DevCenter; trocar numa edição só, com o Jordao).
- CSP `default-src 'none'` nas respostas da API (exceto `/swagger`,
  só em dev/exposto de propósito). HTTPS forçado no host da API é
  regra da Cloudflare, fora do código.
- Cadastro público fail-closed até existir gateway e e-mail de
  ativação: em produção `SIGNUP_PUBLIC_ENABLED=false`,
  `SIGNUP_ALLOW_UNVERIFIED_PAYMENT=false`,
  `SIGNUP_PAYMENT_GATEWAY_ENABLED=false` e
  `SIGNUP_EMAIL_ACTIVATION_ENABLED=false` por padrão. Pagamento só é
  considerado pago com o mock ligado ou a flag de teste; cadastro com
  senha só abre com ativação por e-mail ligada. O signup re-verifica
  pagamento e prontidão no servidor antes de criar a loja.
  `SIGNUP_FORCED_PLAN` trava o plano de todo cadastro.
- Webhook do Mercado Livre só enfileira evento de `user_id` com loja
  conectada, `application_id` conferido quando o ClientId está
  configurado, topic/resource em allowlist e dedupe por `_id`
  (ou hash do payload). Payload ilegível/desconhecido é descartado
  com log, respondendo 200 para não desativar o tópico.
