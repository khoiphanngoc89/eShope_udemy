#!/usr/bin/env bash
set -euo pipefail

GATEWAY_URL="${GATEWAY_URL:-http://localhost:8088}"
ENDPOINT="${GATEWAY_URL%/}/api/catalog/products"

source "$(dirname "${BASH_SOURCE[0]}")/dev-token.sh"
TOKEN="$(dev_token)" # catalog reads need a signed-in user

if command -v kubectl >/dev/null 2>&1; then
    KUBECTL="kubectl"
elif command -v k3s >/dev/null 2>&1; then
    KUBECTL="k3s kubectl"
else
    echo "ERROR: neither kubectl nor k3s found in PATH" >&2
    exit 1
fi

extract_trace_id() {
    local headers_file="$1"
    awk -F': ' 'tolower($1) == "x-trace-id" { gsub(/\r/, "", $2); print $2; exit }' "$headers_file"
}

check_catalog_logs() {
    local trace_id="$1"
    local logs
    logs="$($KUBECTL -n catalog logs deploy/catalogapi --tail=200 | grep -F "$trace_id" || true)"
    if [ -z "$logs" ]; then
        echo "ERROR: no Catalog log lines found for trace_id=$trace_id" >&2
        exit 1
    fi
    echo "Matching Catalog log lines for trace_id=$trace_id:"
    echo "$logs"
}

TMP_HEADERS_1="$(mktemp)"
TMP_HEADERS_2="$(mktemp)"
trap 'rm -f "$TMP_HEADERS_1" "$TMP_HEADERS_2"' EXIT

echo "1. Request without traceparent -> $ENDPOINT"
curl -sS -D "$TMP_HEADERS_1" -o /dev/null -H "Authorization: Bearer $TOKEN" "$ENDPOINT"
TRACE_ID_1="$(extract_trace_id "$TMP_HEADERS_1")"
if [[ ! "$TRACE_ID_1" =~ ^[0-9a-fA-F]{32}$ ]]; then
    echo "ERROR: expected 32-hex-char X-Trace-Id, got '$TRACE_ID_1'" >&2
    exit 1
fi
echo "OK: X-Trace-Id=$TRACE_ID_1"
check_catalog_logs "$TRACE_ID_1"

EXPECTED_TRACE_ID="0af7651916cd43dd8448eb211c80319c"
TRACEPARENT="00-${EXPECTED_TRACE_ID}-b7ad6b7169203331-01"

echo "2. Request with W3C traceparent ($TRACEPARENT) -> $ENDPOINT"
curl -sS -D "$TMP_HEADERS_2" -o /dev/null -H "Authorization: Bearer $TOKEN" -H "traceparent: $TRACEPARENT" "$ENDPOINT"
TRACE_ID_2="$(extract_trace_id "$TMP_HEADERS_2")"
if [ "$TRACE_ID_2" != "$EXPECTED_TRACE_ID" ]; then
    echo "ERROR: expected X-Trace-Id=$EXPECTED_TRACE_ID, got '$TRACE_ID_2'" >&2
    exit 1
fi
echo "OK: X-Trace-Id=$TRACE_ID_2"
check_catalog_logs "$TRACE_ID_2"

SIGNIN_TRACE_ID="1bf7651916cd43dd8448eb211c80319d"
echo "3. Token request through /auth"
curl -sS -f -o /dev/null -H "traceparent: 00-${SIGNIN_TRACE_ID}-b7ad6b7169203331-01" \
    -d grant_type=password -d client_id=eshop-dev-cli -d username=customer1 -d 'password=Dev-customer1!' \
    "${GATEWAY_URL%/}/auth/realms/eshop/protocol/openid-connect/token"
for target in nginx apigateway; do
    if ! $KUBECTL -n gateway logs "deploy/$target" --tail=200 | grep -qF "$SIGNIN_TRACE_ID"; then
        echo "ERROR: no $target log line for sign-in trace_id=$SIGNIN_TRACE_ID" >&2
        exit 1
    fi
    echo "OK: sign-in trace_id found in $target logs"
done
