# Logs por parte da aplicação

Cada linha de log sai em uma linha só, com timestamp UTC, nível, parte da
aplicação entre colchetes, categoria e mensagem:

```text
2026-12-23T15:00:00.000Z info [publish] FarolMl.Service... Publish: anúncio ... publicado como MLB...
2026-12-23T15:00:05.000Z warn [ml] FarolMl.Service... ML 429 em POST /items; aguardando 2.0s...
2026-12-23T15:00:10.000Z warn [outbox] FarolMl.Service... Outbox: publish_ad ... falhou na tentativa 1/5...
```

Partes: `api`, `worker`, `outbox`, `ml`, `publish`, `sync`, `webhook`,
`auth`. A parte vem da categoria da classe e pode ser refinada por escopo
(ex.: comando `publish_ad` do outbox e a chamada de publicação saem como
`[publish]`, mesmo rodando no worker).

Filtrar na VPS:

```bash
docker logs farolml-worker-1 2>&1 | grep '\[publish\]'
docker logs farolml-worker-1 2>&1 | grep -E '\[(outbox|publish)\]'
docker logs farolml-worker-1 2>&1 | grep '\[ml\].*429'
docker logs farolml-api-1 2>&1 | grep '\[auth\]'
docker logs farolml-worker-1 2>&1 | grep -E '\[(sync|webhook)\]'
```

Segredos continuam redigidos pelo formatador antes de imprimir. Status,
tentativas, próxima tentativa e último erro da fila também aparecem no
admin em Integração → Fila de publicação (outbox), e no card do anúncio
quando a publicação está pendente ou falhou.

## Serilog: console, arquivo e Sentry

Api e Worker usam Serilog com três destinos ao mesmo tempo:

- **Console** (`docker logs`), no formato de linha única acima.
- **Arquivo** com rotação diária, retenção de 14 arquivos e teto de
  10 MB por arquivo: `/app/logs/farolml-api-AAAAMMDD.log` e
  `/app/logs/farolml-worker-AAAAMMDD.log`, no volume `logs` do compose
  (sobrevive a deploy/recriação do container). Caminho, retenção e teto
  são configuráveis em `Logging:FilePath`,
  `Logging:RetainedFileCountLimit` e `Logging:FileSizeLimitBytes`.
- **Sentry** (projeto farolml-backend): breadcrumbs a partir de
  Information (anexados ao próximo evento) e evento/issue a partir de
  Error, com as propriedades `Part` (api, worker, outbox, ml, publish,
  sync, webhook, auth) e `HostPart` (api/worker). Api e Worker mandam
  para o mesmo projeto. DSN vem de `Sentry:Dsn`
  (`SENTRY_DSN_BACKEND` no compose, com o DSN do projeto como padrão);
  DSN vazio no `appsettings.json` sem a variável desliga o destino.
  Mensagem, exceção, extras, tags e breadcrumbs passam pela mesma
  redação de segredos do console/arquivo antes do envio.

Na VPS, arquivo do dia:

```bash
docker exec farolml-worker-1 sh -c 'grep "\[publish\]" /app/logs/farolml-worker-$(date -u +%Y%m%d).log'
docker exec farolml-api-1 sh -c 'ls -la /app/logs'
```
