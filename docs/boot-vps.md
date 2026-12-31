# Subida automática do FarolML no reboot da VPS

Objetivo: depois de reiniciar o servidor, Docker, Cloudflare Tunnel e a stack
do FarolML sobem sozinhos, sem ninguém rodar `docker compose up` na mão.

## Como ficou o desenho

São três camadas, porque uma só não cobre o reboot inteiro:

1. **Host/systemd**: `docker.service`, `cloudflared.service` e
   `farolml.service` precisam estar `enabled`. Se o Docker estiver
   desabilitado no boot, nenhuma política de restart de container resolve.
2. **Unit do FarolML**: `scripts/systemd/farolml.service` é `oneshot` com
   `RemainAfterExit=yes`, depende de `docker.service` e
   `network-online.target`, tenta de novo em falha e chama
   `scripts/farolml-boot.sh`.
3. **Containers**: Postgres, Keycloak, Redis, API e Worker usam
   `restart: unless-stopped`. O job `keycloak-realm-theme` e o
   `api-candidate` usam `restart: "no"`, porque são execuções únicas.

O script de boot é idempotente e usa trava de arquivo para duas execuções não
se atropelarem. Ele não faz `pull` nem build no reboot: usa as imagens já
presentes na VPS, que são as do último deploy. A ordem é Postgres/Redis,
Keycloak, job do realm, API/Worker, sempre esperando health quando o serviço
tem healthcheck. No fim ele confere `127.0.0.1:5080/health` e
`127.0.0.1:9000/health/ready`; se falhar, mostra `ps` e as últimas linhas de
log da API, Worker e Keycloak no journal.

## Instalação na VPS, um passo por vez

Pré-requisito: este PR mergeado e deploy feito, para `/opt/farolml/scripts`
receber os arquivos novos. Não rode antes disso.

Passo 1, conferir se os arquivos chegaram:

```bash
ls -l /opt/farolml/scripts/farolml-boot.sh /opt/farolml/scripts/install-farolml-boot.sh /opt/farolml/scripts/systemd/farolml.service
```

Passo 2, instalar e habilitar tudo:

```bash
sudo FAROLML_APP_DIR=/opt/farolml bash /opt/farolml/scripts/install-farolml-boot.sh
```

Esse comando copia a unit para `/etc/systemd/system/farolml.service`, roda
`daemon-reload`, habilita Docker, FarolML e `cloudflared` quando a unit do
túnel existe, e inicia os serviços. Se ele avisar que
`cloudflared.service` não existe, o túnel foi instalado de outro jeito e
precisa ser conferido antes do teste de reboot.

Passo 3, conferir o estado `enabled`:

```bash
systemctl is-enabled docker.service farolml.service cloudflared.service
```

O esperado é `enabled` nas três linhas.

Passo 4, conferir a stack:

```bash
cd /opt/farolml && docker compose -f docker-compose.infra.yml -f docker-compose.app.yml -f docker-compose.prod.yml ps
```

Passo 5, conferir health local:

```bash
curl -fsS http://127.0.0.1:5080/health && curl -fsS http://127.0.0.1:9000/health/ready
```

Passo 6, só depois dos passos acima, testar reboot em janela combinada:

```bash
sudo reboot
```

Depois do reboot, sem subir nada na mão, conferir:

```bash
systemctl --no-pager --full status docker.service farolml.service cloudflared.service
```

```bash
cd /opt/farolml && docker compose -f docker-compose.infra.yml -f docker-compose.app.yml -f docker-compose.prod.yml ps
```

```bash
curl -fsS http://127.0.0.1:5080/health
```

## Logs

```bash
journalctl -u farolml.service -b --no-pager
```

```bash
journalctl -u docker.service -u cloudflared.service -b --no-pager
```

```bash
cd /opt/farolml && docker compose -f docker-compose.infra.yml -f docker-compose.app.yml -f docker-compose.prod.yml logs --tail=100 api worker keycloak postgres redis
```

## Rollback do boot automático

Desligar só a unit do FarolML, sem derrubar a stack que já está rodando:

```bash
sudo systemctl disable farolml.service
```

Voltar a habilitar:

```bash
sudo systemctl enable farolml.service
```

Remover a unit instalada:

```bash
sudo systemctl disable --now farolml.service
```

```bash
sudo rm /etc/systemd/system/farolml.service
```

```bash
sudo systemctl daemon-reload
```

Não desabilite `docker.service` nem `cloudflared.service` no rollback normal:
sem eles a stack e o túnel voltam a depender de subida manual. Rollback de
imagem continua sendo o do `docs/deploy-vps.md`, pela tag SHA no workflow.

## Riscos e limites

- Se a imagem da API/Worker ou do Keycloak não estiver na VPS, o boot falha
  em vez de baixar imagem nova sozinho. Isso é proposital: reboot não deve
  trocar versão sem deploy.
- Se `FAROLML_IMAGE_TAG` não estiver no `.env`, o compose usa `latest`.
  O deploy atual exporta a tag só durante o workflow; para o boot ficar
  determinístico, o `.env` da VPS deve guardar a tag do último deploy bom.
- `restart: unless-stopped` respeita parada manual: container parado na mão
  com `docker compose stop` não volta só pelo restart do Docker, mas a unit
  `farolml.service` roda `compose up` no boot e sobe a stack de novo.
- O job do realm roda em todo boot. Ele já era idempotente por desenho, mas
  se falhar, a unit falha e tenta de novo após 30 segundos.
- A unit não altera Cloudflare nem cria túnel. Ela só habilita
  `cloudflared.service` se essa unit já existir na VPS.
