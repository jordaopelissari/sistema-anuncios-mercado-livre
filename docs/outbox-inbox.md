# Outbox e inbox

Redis guarda sessão do BFF, cache e limite de chamadas ao Mercado Livre. Redis não é fila de entrega e nenhum evento depende de pub/sub.

Webhook do Mercado Livre entra em `ml_webhook_events` no Postgres, com `event_id` único, claim com `FOR UPDATE SKIP LOCKED`, lease de processamento, retry e dead-letter. O Worker Quartz processa a inbox.

Comando para o Mercado Livre entra em `ml_outbox_commands` no Postgres antes da chamada externa: publicar anúncio, pausar anúncio, corrigir preço e responder pergunta. Cada comando tem GUID, loja, agregado, chave de idempotência única, payload, tentativas, próximo horário e erro. O Worker Quartz faz claim com `FOR UPDATE SKIP LOCKED`, lease de processamento, retry exponencial e dead-letter.

A entrega é at-least-once. O Mercado Livre não oferece chave de idempotência para criar anúncio ou responder pergunta, então uma falha depois do sucesso externo e antes da confirmação local pode repetir a chamada. O FarolML reduz esse risco relendo o anúncio atual e usando o `ml_id` já gravado, e a resposta local usa ID determinístico do comando.

Backup do Postgres: `scripts/backup-postgres.sh`. Restauração exige `CONFIRM_RESTORE=farolml` e usa `scripts/restore-postgres.sh`. Limpeza da loja de teste exige `CONFIRM_CLEANUP=pentest-turnstile-loja` e usa `scripts/cleanup-pentest-store.sh`.
