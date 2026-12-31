# Deploy do FarolML — VPS fechada + Cloudflare Tunnel + GitHub Actions

Desenho: o front fica no **Cloudflare Pages** (`farolml.com.br`). A API e o
Keycloak rodam em Docker numa VPS **sem nenhuma porta aberta para a
internet**; quem expõe os dois é o **Cloudflare Tunnel**. O deploy é feito
pelo GitHub Actions: merge na `main` → CI verde → build da imagem da API →
publicação no GHCR → SSH **pelo túnel** (Cloudflare Access com service
token) → `docker compose pull` + `up -d` na VPS. A VPS nunca builda nada.

```
farolml.com.br        → Cloudflare Pages (front)
api.farolml.com.br    → túnel → 127.0.0.1:5080 (API)
auth.farolml.com.br   → túnel → 127.0.0.1:8080 (Keycloak)
ssh.farolml.com.br    → túnel → 127.0.0.1:22   (SSH, protegido por Access)
Postgres e Redis      → só rede interna do Docker, sem porta publicada
```

Primeiro deploy: **mock do Mercado Livre ligado**
(`MERCADOLIVRE_USE_LOCAL=true`) com as lojas fake, para o pentest. Só
depois de corrigir o que o pentest achar é que o mock desliga.

## 1. Túnel e hostnames (Cloudflare)

1. Zero Trust → **Networking → Tunnels → Create a tunnel** → Cloudflared →
   nome `farolml`. A tela mostra o comando de instalação com um token:
   cole **direto na VPS** (o token é segredo, não passe por chat nem git).
   Confira com `systemctl status cloudflared` e o túnel **Healthy** no painel.
2. No túnel, aba **Public Hostnames**, crie os três:
   - `api.farolml.com.br` → `http://localhost:5080`
   - `auth.farolml.com.br` → `http://localhost:8080`
   - `ssh.farolml.com.br` → `ssh://localhost:22`
   O DNS dos subdomínios é criado automaticamente apontando para o túnel.

## 2. Cloudflare Access para o SSH (service token)

Sem isso, qualquer um que conheça `ssh.farolml.com.br` chega na porta 22.
Com Access, só quem tem o service token (o GitHub Actions) e você passam.

1. Zero Trust → **Access → Applications → Add an application →
   Self-hosted**. Nome `FarolML SSH`, domínio `ssh.farolml.com.br`.
2. Crie duas políticas:
   - **Você**: Allow → Emails → seu e-mail (login pelo navegador/OTP).
   - **Deploy**: Service Auth → Service Token → crie um token chamado
     `github-actions-deploy`. Guarde o **Client ID** e o **Client Secret**
     que a tela mostra uma única vez — eles viram secrets do GitHub
     (passo 4), nunca vão para o git nem para o chat.
3. Teste da sua máquina, com o `cloudflared` instalado:
   `cloudflared access ssh --hostname ssh.farolml.com.br` deve abrir o
   login do Access no navegador e depois conectar.

## 3. Preparar a VPS

Docker já instalado. Crie o usuário de deploy (sem senha, só chave) e a
pasta do sistema:

```bash
sudo adduser --disabled-password deploy
sudo usermod -aG docker deploy
sudo mkdir -p /opt/farolml
sudo chown deploy:deploy /opt/farolml
```

Gere a chave de deploy **na sua máquina** (não na VPS):

```bash
ssh-keygen -t ed25519 -f farolml-deploy -C "github-actions-deploy"
```

- A chave **pública** (`farolml-deploy.pub`) vai para
  `/home/deploy/.ssh/authorized_keys` na VPS (permissões 700 na pasta,
  600 no arquivo).
- A chave **privada** (`farolml-deploy`) vira o secret
  `DEPLOY_SSH_PRIVATE_KEY` do GitHub. Depois de cadastrar, apague a cópia
  local ou guarde num cofre — ela é a chave da VPS.

Feche o firewall: nenhuma porta de entrada aberta (o túnel só faz conexão
de saída). Se o provedor tiver firewall no painel, feche tudo nele também;
o SSH continua acessível pelo túnel.

## 4. Secrets e variáveis no GitHub

Settings → Secrets and variables → **Actions**. Nomes exatos que o
workflow espera:

| Secret | Valor |
| --- | --- |
| `DEPLOY_SSH_PRIVATE_KEY` | conteúdo da chave privada `farolml-deploy` |
| `DEPLOY_SSH_USER` | `deploy` |
| `CF_ACCESS_CLIENT_ID` | Client ID do service token (passo 2) |
| `CF_ACCESS_CLIENT_SECRET` | Client Secret do service token |

Variáveis opcionais (aba **Variables**), só se fugir do padrão:
`DEPLOY_SSH_HOST` (padrão `ssh.farolml.com.br`) e `DEPLOY_PATH`
(padrão `/opt/farolml`).

Opcional: Settings → **Environments** → `production` → marque
*Required reviewers* com você mesmo, se quiser aprovar cada deploy na mão.
Sem isso, o deploy roda sozinho após o CI verde.

## 5. Primeiro deploy manual (antes de ligar o automático)

O workflow sincroniza os composes, mas o `.env` da VPS é criado uma vez,
na mão, e nunca é sobrescrito pelo deploy:

```bash
# na VPS, como usuário deploy, depois do primeiro rsync do workflow
# (ou copiando os arquivos manualmente):
cd /opt/farolml
cp .env.prod.example .env
chmod 600 .env
# edite o .env: senhas fortes e únicas (openssl rand -base64 32),
# MERCADOLIVRE_USE_LOCAL=true neste primeiro deploy
```

Para subir a primeira vez sem esperar merge, rode na VPS:

```bash
cd /opt/farolml
docker compose -f docker-compose.infra.yml \
               -f docker-compose.app.yml \
               -f docker-compose.prod.yml \
               up -d postgres keycloak keycloak-realm-theme api redis
curl http://127.0.0.1:5080/health
curl http://127.0.0.1:9000/health/ready
```

A imagem da API (`ghcr.io/jordaopelissari/farolml-api:latest`) só existe
depois que o workflow rodar uma vez. Para o primeiro pull manual, o
pacote no GHCR precisa estar acessível: ou rode o workflow uma vez
(Actions → Deploy → Run workflow) e deixe ele fazer tudo, ou faça
`docker login ghcr.io` na VPS com um token pessoal só de leitura de
pacotes. O caminho recomendado é o workflow.

## 6. Deploy automático e acompanhamento

- Merge na `main` → workflow **CI** roda → verde, o workflow **Deploy**
  builda a imagem com tag = SHA do commit (e `latest`), publica no GHCR,
  sincroniza composes/infra para `/opt/farolml`, faz pull e
  `up -d` dos serviços, e só termina verde com API e Keycloak saudáveis
  (health check de até 5 minutos; se não subir, o job falha e mostra o
  `docker ps`).
- Acompanhe em **Actions → Deploy**. O job de deploy fica no environment
  `production`, com link para https://farolml.com.br.
- O `.env` da VPS não é tocado pelo deploy. Mudança de variável de
  ambiente é manual na VPS, seguida de um redeploy (passo 7) ou
  `docker compose ... up -d` na mão.

## 7. Rollback

Cada imagem fica no GHCR com a tag do SHA do commit. Para voltar:

Actions → **Deploy → Run workflow** → informe em `image_tag` o SHA do
commit anterior (a tag aparece no histórico de deploys e no GHCR). O
workflow pula o build e sobe aquela imagem direto, com o mesmo health
check. Rollback de banco não é automático: se uma versão nova tiver
mudado schema/procedures, avalie antes de voltar a imagem.

## 8. Subida automática no reboot

Docker, túnel e stack precisam subir sozinhos depois de reiniciar a VPS.
O desenho, a instalação da unit systemd, os comandos de conferência, logs e
rollback estão em `docs/boot-vps.md`. Não basta `restart` nos containers se
`docker.service` estiver desabilitado no boot.

## 9. O que continua manual

- **Front no Cloudflare Pages**: conectar o repositório no Pages (build do
  `frontend/`) apontando `config.json` para `https://api.farolml.com.br`
  e `https://auth.farolml.com.br`. Fora deste workflow de propósito.
- **DevCenter do Mercado Livre**: redirect
  `https://api.farolml.com.br/api/ml/callback` e webhook
  `https://api.farolml.com.br/api/ml/webhook`, numa edição só, quando for
  desligar o mock.
- **Backup do Postgres**: volume `pgdata` na VPS; agendar dump para fora
  da máquina antes de entrar cliente pagante.

## 10. Ativar o workflow de deploy (uma vez)

O workflow pronto está em `docs/github-workflows/deploy.yml`. Ele precisa
morar em `.github/workflows/deploy.yml` para o GitHub executar — a cópia
em `docs/` existe porque a integração que publica os commits não tem
permissão de escrita em `.github/workflows/*` (403). Para ativar, copie o
conteúdo para `.github/workflows/deploy.yml` pela interface web do GitHub
(Add file → Create new file) na branch do deploy, ou mova o arquivo num
commit local. Depois de ativado, a cópia em `docs/` pode ser apagada.


## Worker (branch `refactor`, etapa 1)

A mesma imagem `farolml-api` publica Api e Worker
(`/app/worker/MpIa.Worker.dll`); os composes ganharam o serviço
`worker` reutilizando a imagem, com os jobs Quartz (polling,
webhook, token, importação) ligáveis por `WORKER_*_ENABLED` no
`.env`. O workflow de deploy atual sobe só
`postgres keycloak keycloak-realm-theme api redis` — para o Worker
subir no deploy automático, o fechamento precisa incluir `worker`
nessa lista (mudança de workflow marcada, fora desta etapa) ou subir
manual com `docker compose ... up -d worker`. Sem o Worker, a Api
funciona, mas polling/webhook/importação ficam parados (a importação
fica `queued` no banco e roda quando o Worker subir).

## Etapa 2 do refactor (branch `refactor`)

`docs/github-workflows/deploy.yml` foi sincronizado com o workflow
ativo (contexto `env` corrigido, sincronização sem rsync via tar,
criação da rede `mpia-net` antes do compose) e inclui `worker` na
lista do `up -d` **apenas na cópia documental — mudança de teste /
pendente de ativação**: o workflow ativo ainda não sobe o worker.
Ativar é copiar a cópia para `.github/workflows/deploy.yml` numa
mudança de workflow marcada, com CI verde, fora do refactor.
