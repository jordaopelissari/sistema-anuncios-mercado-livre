#!/usr/bin/env bash
set -euo pipefail
deploy_path="${DEPLOY_PATH:-/opt/farolml}"
backup_file="${1:-}"
if [ -z "$backup_file" ] || [ ! -f "$backup_file" ]; then
  printf 'Informe o arquivo de backup existente.\n' >&2
  exit 1
fi
if [ "${CONFIRM_RESTORE:-}" != "farolml" ]; then
  printf 'Defina CONFIRM_RESTORE=farolml para restaurar.\n' >&2
  exit 1
fi
if [ -f "$backup_file.sha256" ]; then
  sha256sum -c "$backup_file.sha256"
fi
cd "$deploy_path"
docker compose -f docker-compose.infra.yml -f docker-compose.app.yml -f docker-compose.prod.yml exec -T postgres pg_restore -U mpia -d mpia --clean --if-exists --no-owner < "$backup_file"
