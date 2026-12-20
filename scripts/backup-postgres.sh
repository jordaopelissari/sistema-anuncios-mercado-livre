#!/usr/bin/env bash
set -euo pipefail
deploy_path="${DEPLOY_PATH:-/opt/farolml}"
backup_dir="${BACKUP_DIR:-$deploy_path/backups}"
retention_days="${BACKUP_RETENTION_DAYS:-14}"
mkdir -p "$backup_dir"
stamp="$(date -u +%Y%m%dT%H%M%SZ)"
file="$backup_dir/farolml-$stamp.dump"
cd "$deploy_path"
docker compose -f docker-compose.infra.yml -f docker-compose.app.yml -f docker-compose.prod.yml exec -T postgres pg_dump -U mpia -d mpia -Fc > "$file.tmp"
mv "$file.tmp" "$file"
sha256sum "$file" > "$file.sha256"
find "$backup_dir" -name 'farolml-*.dump' -mtime "+$retention_days" -delete
find "$backup_dir" -name 'farolml-*.dump.sha256' -mtime "+$retention_days" -delete
printf '%s\n' "$file"
