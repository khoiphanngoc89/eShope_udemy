#!/usr/bin/env bash
set -euo pipefail

# Use the k3s bundled kubectl when none is on PATH (same fallback as gen-dev-cert.sh).
if ! command -v kubectl >/dev/null 2>&1; then
  SUDO=sudo
  if [ "$(id -u)" -eq 0 ]; then SUDO=; fi
  kubectl() {
    $SUDO k3s kubectl "$@"
  }
fi

realm_file="$(dirname "$0")/../deploy/keycloak/eshop-realm.dev.json"

client_secret() {
  python3 - "$realm_file" "$1" <<'PY'
import json
import sys

with open(sys.argv[1], encoding="utf-8") as realm_file:
    realm = json.load(realm_file)

client = next((item for item in realm["clients"] if item["clientId"] == sys.argv[2]), None)
if client is None or not client.get("secret"):
    raise SystemExit(f"Missing secret for client {sys.argv[2]}")
print(client["secret"])
PY
}

apply_secret() {
  local namespace="$1"
  local name="$2"
  shift 2
  kubectl -n "$namespace" create secret generic "$name" "$@" --dry-run=client -o yaml | kubectl apply -f -
}

grafana_secret="$(client_secret grafana)"
kafka_ui_secret="$(client_secret kafka-ui)"
kibana_secret="$(client_secret kibana-proxy)"

apply_secret viewer grafana-oidc --from-literal="client-secret=$grafana_secret"
apply_secret search kafka-ui-oidc --from-literal="client-secret=$kafka_ui_secret"

if kubectl -n search get secret kibana-proxy-oidc >/dev/null 2>&1; then
  cookie_secret="$(kubectl -n search get secret kibana-proxy-oidc -o jsonpath='{.data.cookie-secret}' | base64 --decode)"
  if [[ -z "$cookie_secret" ]]; then
    cookie_secret="$(openssl rand -base64 24 | tr '+/' '-_')"
  fi
else
  cookie_secret="$(openssl rand -base64 24 | tr '+/' '-_')"
fi
apply_secret search kibana-proxy-oidc \
  --from-literal="client-secret=$kibana_secret" \
  --from-literal="cookie-secret=$cookie_secret"
