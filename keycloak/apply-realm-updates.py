#!/usr/bin/env python3
"""Aplica as atualizações do realm MP-IA num Keycloak já existente.

O Keycloak só importa o realm-export na PRIMEIRA subida (volume vazio):
quem já tem o realm criado não recebe as mudanças do MP-IA-realm.json
(SMTP para o e-mail de redefinição de senha, mapper do atributo `loja`).
Este script roda como serviço `keycloak-realm-update` no compose da
infra, DEPOIS do Keycloak subir: lê o realm pela Admin API, aplica o
que falta e devolve o realm inteiro (PUT com a representação completa —
nunca parcial, para não apagar nada).

Variáveis de ambiente: KEYCLOAK_URL (http://keycloak:8080),
KEYCLOAK_ADMIN / KEYCLOAK_ADMIN_PASSWORD (admin do Keycloak).
Idempotente: rodar de novo não muda nada.
"""

import json
import os
import sys
import time
import urllib.parse
import urllib.request

BASE = os.environ.get("KEYCLOAK_URL", "http://keycloak:8080").rstrip("/")
# No Keycloak 26 o health fica na porta de management (9000), não na 8080
# (o mesmo motivo do healthcheck do compose). A Admin API continua na 8080.
HEALTH_BASE = BASE.replace(":8080", ":9000")
ADMIN = os.environ.get("KEYCLOAK_ADMIN", "admin")
PASSWORD = os.environ.get("KEYCLOAK_ADMIN_PASSWORD", "admin")
REALM = "MP-IA"


def req(method, path, token=None, body=None):
    data = json.dumps(body).encode() if body is not None else None
    r = urllib.request.Request(BASE + path, data=data, method=method)
    r.add_header("Content-Type", "application/json")
    if token:
        r.add_header("Authorization", "Bearer " + token)
    with urllib.request.urlopen(r, timeout=10) as resp:
        raw = resp.read().decode()
        return json.loads(raw) if raw else None


def esperar_keycloak():
    for _ in range(60):
        try:
            with urllib.request.urlopen(HEALTH_BASE + "/health/ready", timeout=10) as resp:
                resp.read()
            return True
        except Exception:
            time.sleep(2)
    return False


def token_admin():
    data = urllib.parse.urlencode(
        {
            "grant_type": "password",
            "client_id": "admin-cli",
            "username": ADMIN,
            "password": PASSWORD,
        }
    ).encode()
    r = urllib.request.Request(
        BASE + "/realms/master/protocol/openid-connect/token",
        data=data,
        method="POST",
    )
    with urllib.request.urlopen(r, timeout=10) as resp:
        return json.loads(resp.read().decode())["access_token"]


def main():
    if not esperar_keycloak():
        print("keycloak-realm-update: Keycloak não respondeu a tempo.", flush=True)
        return 1
    token = token_admin()
    realm = req("GET", f"/admin/realms/{REALM}", token)
    mudou = False

    smtp = realm.get("smtpServer") or {}
    if smtp.get("host") != "mailhog":
        realm["smtpServer"] = {
            "host": "mailhog",
            "port": "1025",
            "from": "noreply@mpia.local",
            "fromDisplayName": "Sistema de Anúncios — Mercado Livre",
            "replyTo": "",
            "replyToDisplayName": "",
            "envelopeFrom": "",
            "starttls": "",
            "auth": "",
            "ssl": "",
            "user": "",
            "password": "",
        }
        mudou = True
        print("keycloak-realm-update: SMTP configurado (MailHog).", flush=True)

    for client in realm.get("clients", []):
        if client.get("clientId") != "mpia-front":
            continue
        mappers = client.setdefault("protocolMappers", [])
        if not any(m.get("name") == "loja" for m in mappers):
            mappers.append(
                {
                    "name": "loja",
                    "protocol": "openid-connect",
                    "protocolMapper": "oidc-usermodel-attribute-mapper",
                    "consentRequired": False,
                    "config": {
                        "userinfo.token.claim": "true",
                        "user.attribute": "loja",
                        "id.token.claim": "true",
                        "access.token.claim": "true",
                        "claim.name": "loja",
                        "jsonType.label": "String",
                        "multivalued": "false",
                    },
                }
            )
            mudou = True
            print("keycloak-realm-update: mapper `loja` adicionado ao client mpia-front.",
                  flush=True)

    if mudou:
        req("PUT", f"/admin/realms/{REALM}", token, realm)
        print("keycloak-realm-update: realm MP-IA atualizado.", flush=True)
    else:
        print("keycloak-realm-update: realm MP-IA já estava atualizado.", flush=True)
    return 0


if __name__ == "__main__":
    sys.exit(main())
