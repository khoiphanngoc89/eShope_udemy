#!/usr/bin/env bash
set -euo pipefail

GATEWAY_URL="${GATEWAY_URL:-http://localhost:8088}"
KEYCLOAK_URL="${KEYCLOAK_URL:-http://localhost:8088/auth}"
# Admin API for --promote only; needs ADMIN_PORT_FORWARD=true on the port-forward script.
KEYCLOAK_ADMIN_URL="${KEYCLOAK_ADMIN_URL:-http://localhost:8180/auth}"
PROMOTE=false

if [[ "${1:-}" == "--promote" ]]; then
  PROMOTE=true
fi

declare -A PASSWORDS=(
  [customer1]="Dev-customer1!"
  [manager1]="Dev-manager1!"
  [admin1]="Dev-admin1!"
)

get_token() {
  local user="$1"
  local pass="$2"
  local resp
  resp=$(curl -sf -X POST "${KEYCLOAK_URL}/realms/eshop/protocol/openid-connect/token" \
    -d "grant_type=password" \
    -d "client_id=eshop-dev-cli" \
    -d "username=${user}" \
    -d "password=${pass}")
  python3 -c 'import sys,json; print(json.load(sys.stdin)["access_token"])' <<< "${resp}"
}

call_gw() {
  local method="$1"
  local path="$2"
  local token="${3:-}"
  local body="${4:-}"
  local args=(-s -o /dev/null -w "%{http_code}" -X "${method}")
  if [[ -n "${token}" ]]; then
    args+=(-H "Authorization: Bearer ${token}")
  fi
  if [[ -n "${body}" ]]; then
    args+=(-H "Content-Type: application/json" -d "${body}")
  fi
  curl "${args[@]}" "${GATEWAY_URL}${path}"
}

check_case() {
  local caller="$1"
  local op="$2"
  local expected="$3"
  local status="$4"
  local result="FAIL"

  if [[ "${expected}" == "allowed" ]]; then
    if [[ "${status}" != "401" && "${status}" != "403" ]]; then
      result="PASS"
    fi
  elif [[ "${expected}" == "401" || "${expected}" == "403" ]]; then
    if [[ "${status}" == "${expected}" ]]; then
      result="PASS"
    fi
  fi

  printf "%-12s | %-28s | %-8s | %-6s | %s\n" "${caller}" "${op}" "${expected}" "${status}" "${result}"
  [[ "${result}" == "PASS" ]]
}

failures=0
printf "%-12s | %-28s | %-8s | %-6s | %s\n" "Caller" "Operation" "Expected" "Status" "Result"
printf "%s\n" "-------------+------------------------------+----------+--------+-------"

declare -A TOKENS
for user in customer1 manager1 admin1; do
  TOKENS["${user}"]="$(get_token "${user}" "${PASSWORDS[${user}]}")"
done

run_matrix_for() {
  local caller="$1"
  local token="$2"
  local exp_read="$3"
  local exp_write="$4"
  local exp_import="$5"

  local s
  s=$(call_gw GET "/api/catalog/products" "${token}")
  check_case "${caller}" "GET /api/catalog/products" "${exp_read}" "${s}" || failures=$((failures + 1))

  s=$(call_gw GET "/api/catalog/products/00000000-0000-0000-0000-000000000001" "${token}")
  check_case "${caller}" "GET /api/catalog/products/{id}" "${exp_read}" "${s}" || failures=$((failures + 1))

  s=$(call_gw POST "/api/catalog/products" "${token}" "{}")
  check_case "${caller}" "POST /api/catalog/products" "${exp_write}" "${s}" || failures=$((failures + 1))

  s=$(call_gw PUT "/api/catalog/products/00000000-0000-0000-0000-000000000001" "${token}" "{}")
  check_case "${caller}" "PUT /api/catalog/products/{id}" "${exp_write}" "${s}" || failures=$((failures + 1))

  s=$(call_gw POST "/api/catalog/products/import" "${token}" "{}")
  check_case "${caller}" "POST /api/catalog/products/import" "${exp_import}" "${s}" || failures=$((failures + 1))
}

run_matrix_for "anonymous" "" "allowed" "401" "401"
run_matrix_for "customer1" "${TOKENS[customer1]}" "allowed" "403" "403"
run_matrix_for "manager1" "${TOKENS[manager1]}" "allowed" "allowed" "403"
run_matrix_for "admin1" "${TOKENS[admin1]}" "allowed" "allowed" "allowed"

if [[ "${PROMOTE}" == "true" ]]; then
  echo ""
  echo "Running SC-011 promotion check for customer1 -> CatalogManager..."
  if ! curl -sf -o /dev/null "${KEYCLOAK_ADMIN_URL}/realms/master"; then
    echo "ERROR: Keycloak admin API unreachable at ${KEYCLOAK_ADMIN_URL}. Run: ADMIN_PORT_FORWARD=true bash deploy/k8s/port-forward-localhost.sh" >&2
    exit 1
  fi
  admin_resp=$(curl -sf -X POST "${KEYCLOAK_ADMIN_URL}/realms/master/protocol/openid-connect/token" \
    -d "grant_type=password" \
    -d "client_id=admin-cli" \
    -d "username=admin" \
    -d "password=admin")
  admin_token=$(python3 -c 'import sys,json; print(json.load(sys.stdin)["access_token"])' <<< "${admin_resp}")

  user_id=$(curl -sf -H "Authorization: Bearer ${admin_token}" \
    "${KEYCLOAK_ADMIN_URL}/admin/realms/eshop/users?username=customer1" \
    | python3 -c 'import sys,json; print(json.load(sys.stdin)[0]["id"])')

  role_json=$(curl -sf -H "Authorization: Bearer ${admin_token}" \
    "${KEYCLOAK_ADMIN_URL}/admin/realms/eshop/roles/CatalogManager")

  revert_role() {
    curl -sf -X DELETE -H "Authorization: Bearer ${admin_token}" \
      -H "Content-Type: application/json" \
      -d "[${role_json}]" \
      "${KEYCLOAK_ADMIN_URL}/admin/realms/eshop/users/${user_id}/role-mappings/realm" >/dev/null || true
  }
  trap revert_role EXIT

  curl -sf -X POST -H "Authorization: Bearer ${admin_token}" \
    -H "Content-Type: application/json" \
    -d "[${role_json}]" \
    "${KEYCLOAK_ADMIN_URL}/admin/realms/eshop/users/${user_id}/role-mappings/realm"

  promoted_token="$(get_token "customer1" "${PASSWORDS[customer1]}")"
  s=$(call_gw POST "/api/catalog/products" "${promoted_token}" "{}")
  check_case "customer1+" "POST /api/catalog/products" "allowed" "${s}" || failures=$((failures + 1))
fi

# Token claim set (FR-006h): no personal data beyond the user id and username.
claims_token="$(get_token "admin1" "${PASSWORDS[admin1]}")"
if ! python3 - "${claims_token}" <<'PY'
import base64, json, sys
part = sys.argv[1].split(".")[1]
claims = json.loads(base64.urlsafe_b64decode(part + "=" * (-len(part) % 4)))
extra = [c for c in ("email", "email_verified", "name", "given_name", "family_name", "address", "phone_number") if c in claims]
if extra:
    print("token carries personal claims: " + ", ".join(extra))
    sys.exit(1)
PY
then
  failures=$((failures + 1))
else
  echo "token claims: no personal data beyond sub and preferred_username (PASS)"
fi

if [[ "${failures}" -gt 0 ]]; then
  echo "FAILED: ${failures} check(s) failed."
  exit 1
fi

echo "ALL CHECKS PASSED."
