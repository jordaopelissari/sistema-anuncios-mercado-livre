# E-mail do sistema (ativação e reset de senha) — Resend

O e-mail de ativação do cadastro (confirmar endereço e criar a
senha), o "Esqueci minha senha" e os demais e-mails de conta saem
pelo Keycloak (realm `MP-IA`, tema de e-mail `mpia`, identidade
FarolML).

- **Desenvolvimento local:** MailHog, como sempre — nada muda. O
  e-mail aparece em http://localhost:8025.
- **Produção:** Resend (plano free: 3.000 e-mails/mês, 100/dia —
  sobra para reset de senha). O SMTP é aplicado ao realm pelo job
  `keycloak-realm-theme` a cada subida da infra, só quando as
  variáveis abaixo existem. Sem variáveis, dev continua no MailHog.

## Variáveis de ambiente (produção)

Definir na VPS (arquivo `.env` ao lado do compose, fora do git) ou
no ambiente do serviço. **A API key nunca vai para o git nem para
chat.**

| Variável | Valor | Obrigatória |
|---|---|---|
| `RESEND_API_KEY` | API key do Resend (começa com `re_`) | sim |
| `EMAIL_FROM` | remetente no domínio verificado, `nao-responda@farolml.com.br` | sim |
| `EMAIL_FROM_NAME` | nome exibido (padrão `FarolML`) | não |
| `EMAIL_REPLY_TO` | endereço de resposta (opcional) | não |
| `EMAIL_REQUIRED` | `true` só depois de verificado/testado: a infra falha ao subir sem Resend, em vez de cair no MailHog | não |
| `SMTP_HOST` | padrão `smtp.resend.com` | não |
| `SMTP_PORT` | `465` (SSL, padrão) ou `587` (STARTTLS); outra porta faz o job falhar | não |

O usuário SMTP do Resend é sempre `resend` e a senha é a API key —
isso já está fixo no job, não precisa configurar.

## Passo a passo (uma vez)

1. Criar a conta no Resend (resend.com) e gerar uma API key com
   permissão de envio.
2. Adicionar o domínio `farolml.com.br` no Resend (Domains → Add
   Domain), região São Paulo se disponível. Sem domínio verificado,
   o Resend só envia para o e-mail da própria conta.
3. Criar os registros DNS que o Resend mostrar, no DNS da
   Cloudflare:
   - **DKIM:** registro TXT (ou CNAME, conforme o Resend indicar)
     com o valor exato da tela.
   - **SPF:** TXT no subdomínio de envio indicado, valor do Resend.
   - **DMARC:** TXT em `_dmarc` — começar com
     `v=DMARC1; p=none; rua=mailto:nao-responda@farolml.com.br` e
     apertar para `p=quarantine`/`p=reject` depois de validar.
4. Aguardar o domínio ficar "Verified" no Resend.
5. Definir no `.env` da VPS, sem mudar mais nada de configuração:
   `RESEND_API_KEY=<chave>`, `EMAIL_FROM=nao-responda@farolml.com.br`
   e `EMAIL_FROM_NAME=FarolML`. Depois reiniciar a infra:

   ```bash
   # desenvolvimento:
   docker compose -f docker-compose.infra.yml up -d
   docker compose -f docker-compose.infra.yml logs keycloak-realm-theme
   # produção (VPS, os três composes juntos):
   docker compose -f docker-compose.infra.yml \
     -f docker-compose.app.yml -f docker-compose.prod.yml \
     up -d keycloak-realm-theme
   # esperado: "MP-IA realm: SMTP Resend aplicado (...)"
   ```

   Definir só uma das duas (`RESEND_API_KEY` sem `EMAIL_FROM`)
   faz o job falhar com erro claro, em vez de manter o MailHog em
   silêncio. Depois do primeiro teste de ponta a ponta, ligar
   `EMAIL_REQUIRED=true` para qualquer subida sem Resend falhar.

## Testar o reset de ponta a ponta

1. Abrir o sistema, clicar em "Esqueci minha senha" e informar um
   e-mail real de uma conta de teste.
2. O e-mail chega com assunto "FarolML — redefinir sua senha",
   identidade azul-noite/amarelo e botão "Criar nova senha".
3. Clicar no botão, definir a nova senha e entrar com ela.
4. Se não chegar: conferir no painel do Resend (Logs) se o envio
   foi aceito; erro de domínio não verificado aparece lá. No
   Keycloak, Realm settings → Email → "Test connection" valida o
   SMTP sem disparar reset.

## Rotacionar a chave

Gerar nova API key no Resend, trocar `RESEND_API_KEY` no ambiente,
reiniciar a infra (o job reaplica) e revogar a antiga.

## Checklist de ativação (Resend depois Google)

Ordem combinada: e-mail do domínio primeiro, Google SSO depois.
Tudo no código já está pronto; só faltam os cadastros externos.

1. Resend: conta, domínio `farolml.com.br` verificado (DKIM/SPF/
   DMARC no DNS), API key de envio.
2. `.env` da VPS: `RESEND_API_KEY`, `EMAIL_FROM` e
   `EMAIL_FROM_NAME` preenchidos; reiniciar a infra (os três
   composes em produção) e testar reset de senha e ativação de
   cadastro de ponta a ponta. Só então ligar
   `EMAIL_REQUIRED=true`, `SIGNUP_EMAIL_ACTIVATION_ENABLED=true` e
   recriar a API.
3. Google Cloud: projeto, consentimento OAuth publicado e OAuth
   client Web com as origens e o redirect de
   `docs/cadastro-planos-conexao.md`.
4. `.env` da VPS: `GOOGLE_CLIENT_ID` e `GOOGLE_CLIENT_SECRET`;
   reiniciar a infra e testar Entrar com Google no login e no
   cadastro.
5. Segredos só no `.env` da VPS: nunca no git, nunca no chat,
   nunca no front.
