#!/usr/bin/env bash
set -euo pipefail

app_dir="${FAROLML_APP_DIR:-/opt/farolml}"
unit_source="$app_dir/scripts/systemd/farolml.service"
unit_target="/etc/systemd/system/farolml.service"

if [[ "${EUID}" -ne 0 ]]; then
  echo "install-farolml-boot: run with sudo" >&2
  exit 1
fi

if [[ ! -f "$unit_source" ]]; then
  echo "install-farolml-boot: $unit_source not found" >&2
  exit 1
fi

chmod 0755 "$app_dir/scripts/farolml-boot.sh" "$app_dir/scripts/install-farolml-boot.sh"
install -m 0644 "$unit_source" "$unit_target"
systemctl daemon-reload
systemctl enable docker.service
systemctl enable farolml.service

if systemctl list-unit-files cloudflared.service --no-legend 2>/dev/null | grep -q '^cloudflared\.service'; then
  systemctl enable cloudflared.service
else
  echo "install-farolml-boot: cloudflared.service not found; tunnel was not enabled" >&2
fi

systemctl start docker.service
systemctl start farolml.service

if systemctl list-unit-files cloudflared.service --no-legend 2>/dev/null | grep -q '^cloudflared\.service'; then
  systemctl start cloudflared.service
fi

systemctl --no-pager --full status docker.service farolml.service || true
if systemctl list-unit-files cloudflared.service --no-legend 2>/dev/null | grep -q '^cloudflared\.service'; then
  systemctl --no-pager --full status cloudflared.service || true
fi
