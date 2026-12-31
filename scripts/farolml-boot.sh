#!/usr/bin/env bash
set -euo pipefail

app_dir="${FAROLML_APP_DIR:-/opt/farolml}"
lock_file="${FAROLML_BOOT_LOCK:-/run/lock/farolml-boot.lock}"

exec 9>"$lock_file"
if ! flock -n 9; then
  echo "farolml-boot: another boot run is already in progress"
  exit 0
fi

cd "$app_dir"

if [[ ! -f .env ]]; then
  echo "farolml-boot: $app_dir/.env not found" >&2
  exit 1
fi

for attempt in $(seq 1 60); do
  if docker info >/dev/null 2>&1; then
    break
  fi
  if [[ "$attempt" == "60" ]]; then
    echo "farolml-boot: Docker did not become ready" >&2
    exit 1
  fi
  sleep 2
done

compose=(
  docker compose
  -f docker-compose.infra.yml
  -f docker-compose.app.yml
  -f docker-compose.prod.yml
)

docker network inspect mpia-net >/dev/null 2>&1 || docker network create mpia-net

echo "farolml-boot: starting postgres and redis"
"${compose[@]}" up -d --wait postgres redis

echo "farolml-boot: starting keycloak"
"${compose[@]}" up -d --wait keycloak

echo "farolml-boot: applying keycloak realm job"
"${compose[@]}" up --abort-on-container-exit --exit-code-from keycloak-realm-theme keycloak-realm-theme

echo "farolml-boot: starting api and worker"
"${compose[@]}" up -d --wait api worker

for attempt in $(seq 1 60); do
  if curl -fsS http://127.0.0.1:5080/health >/dev/null \
    && curl -fsS http://127.0.0.1:9000/health/ready >/dev/null; then
    echo "farolml-boot: api and keycloak are healthy"
    "${compose[@]}" ps
    exit 0
  fi
  sleep 5
done

echo "farolml-boot: health check timed out" >&2
"${compose[@]}" ps >&2 || true
"${compose[@]}" logs --tail=100 api worker keycloak >&2 || true
exit 1
