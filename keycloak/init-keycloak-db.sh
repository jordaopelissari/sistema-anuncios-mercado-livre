#!/bin/sh
# Cria o banco `keycloak` se ainda não existir (idempotente).
# O Keycloak precisa desse banco antes de subir (KC_DB_URL aponta para ele).
#
# Por que não um `psql ... | grep -q 1 || psql ... CREATE` inline no compose:
# o pipe esconde o erro real do psql (falha de conexão vira exit 2 do
# container e o `keycloak` nem tenta subir, por depender de
# `service_completed_successfully`). Aqui há uma só chamada idempotente,
# com espera explícita pelo Postgres e erro claro no log.
set -eu

# Espera o Postgres aceitar conexões. O depends_on com service_healthy só
# diz que o pg_isready passou uma vez; a autenticação pode não estar pronta
# no instante em que este container arranca.
for i in $(seq 1 30); do
  if pg_isready -h "${PGHOST:-postgres}" -U "${PGUSER:-mpia}" -d postgres >/dev/null 2>&1; then
    break
  fi
  echo "init-keycloak-db: aguardando postgres ($i/30)..."
  sleep 2
done
pg_isready -h "${PGHOST:-postgres}" -U "${PGUSER:-mpia}" -d postgres \
  || { echo "init-keycloak-db: postgres não ficou pronto"; exit 1; }

# Uma só checagem idempotente: se o banco não existe, cria. Sem \gexec:
# dentro de `psql -c "..."` a barra não é interpretada como meta-comando
# e o Postgres devolve "syntax error at or near \" — o que derrubava o
# job de infra do CI (init-keycloak-db exit 1).
if [ "$(psql -tAc "SELECT 1 FROM pg_database WHERE datname='keycloak'" -h "${PGHOST:-postgres}" -U "${PGUSER:-mpia}" -d postgres)" != "1" ]; then
  psql -v ON_ERROR_STOP=1 -h "${PGHOST:-postgres}" -U "${PGUSER:-mpia}" -d postgres \
    -c "CREATE DATABASE keycloak"
fi

echo "init-keycloak-db: banco keycloak pronto"
