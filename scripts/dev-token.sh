#!/usr/bin/env bash
# Source this file, then call: dev_token [user] [password]
# Prints an access token for a dev realm user (default customer1), fetched through the gateway
# the same way a browser does. Catalog reads need a token, so the check and load scripts use it.
dev_token() {
  local user="${1:-customer1}" pass="${2:-Dev-customer1!}"
  curl -sf -X POST "${GATEWAY_URL:-http://localhost:8088}/auth/realms/eshop/protocol/openid-connect/token" \
    -d "grant_type=password" -d "client_id=eshop-dev-cli" \
    -d "username=${user}" --data-urlencode "password=${pass}" |
    python3 -c 'import sys,json; print(json.load(sys.stdin)["access_token"])'
}
