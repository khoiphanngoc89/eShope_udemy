#!/usr/bin/env bash
# Checks FR-006g / SC-012: tools sit behind Keycloak and only Administrator gets in.
# Needs the port-forwards from deploy/k8s/port-forward-localhost.sh (8088, 3000, 8080, 5601).
set -uo pipefail

KEYCLOAK_URL="${KEYCLOAK_URL:-http://localhost:8088/auth}"
REALM_FILE="${REALM_FILE:-$(dirname "$0")/../deploy/keycloak/eshop-realm.dev.json}"
SKIP_TOOLS="${SKIP_TOOLS:-false}"

declare -A PASSWORDS=([customer1]="Dev-customer1!" [manager1]="Dev-manager1!" [admin1]="Dev-admin1!")
declare -A EXPECT=([customer1]=denied [manager1]=denied [admin1]=allowed)
declare -A REDIRECT=(
  [grafana]="http://localhost:3000/login/generic_oauth"
  [kafka-ui]="http://localhost:8080/login/oauth2/code/keycloak"
  [kibana-proxy]="http://localhost:5601/oauth2/callback")
declare -A TOOL_URL=(
  [grafana]="http://localhost:3000/"
  [kafka-ui]="http://localhost:8080/"
  [kibana-proxy]="http://localhost:5601/")

fail=0
row() { printf '%-14s | %-10s | %-8s | %-8s | %s\n' "$@"; }

client_secret() {
  python3 -c 'import json,sys
r=json.load(open(sys.argv[1],encoding="utf-8"))
print(next(c["secret"] for c in r["clients"] if c["clientId"]==sys.argv[2]))' "$REALM_FILE" "$1"
}

# Signs in through the browser flow; prints "allowed" when Keycloak redirects back with a code, else "denied".
browser_login() {
  local client="$1" user="$2" pass="$3" jar page action loc
  jar=$(mktemp)
  page=$(curl -s -c "$jar" -b "$jar" -G "${KEYCLOAK_URL}/realms/eshop/protocol/openid-connect/auth" \
    --data-urlencode "client_id=${client}" --data-urlencode "response_type=code" \
    --data-urlencode "scope=openid" --data-urlencode "redirect_uri=${REDIRECT[$client]}" \
    --data-urlencode "state=check")
  action=$(python3 -c 'import re,sys,html
m=re.search(r"action=\"([^\"]+)\"",sys.stdin.read())
print(html.unescape(m.group(1)) if m else "")' <<< "$page")
  if [[ -z "$action" ]]; then echo "denied"; rm -f "$jar"; return; fi
  loc=$(curl -s -o /dev/null -c "$jar" -b "$jar" -w '%{redirect_url}' -X POST "$action" \
    --data-urlencode "username=${user}" --data-urlencode "password=${pass}" --data-urlencode "credentialId=")
  rm -f "$jar"
  if [[ "$loc" == "${REDIRECT[$client]}"* && "$loc" == *"code="* ]]; then echo "allowed"; else echo "denied"; fi
}

# Full round trip: tool -> Keycloak sign-in -> back at the tool with a session.
# "inside" = the tool answered 200 after sign-in (Kibana may answer 502/503 while Elasticsearch is down; the proxy still let the user through).
tool_round_trip() {
  local client="$1" user="$2" pass="$3" jar page action final
  jar=$(mktemp)
  page=$(curl -s -L --max-redirs 8 -c "$jar" -b "$jar" "${TOOL_URL[$client]}")
  action=$(python3 -c 'import re,sys,html
m=re.search(r"action=\"([^\"]+)\"",sys.stdin.read())
print(html.unescape(m.group(1)) if m else "")' <<< "$page")
  if [[ -z "$action" ]]; then echo "no-login-form"; rm -f "$jar"; return; fi
  final=$(curl -s -o /dev/null -L --max-redirs 10 -c "$jar" -b "$jar" -w '%{http_code} %{url_effective}' "$action"     --data-urlencode "username=${user}" --data-urlencode "password=${pass}" --data-urlencode "credentialId=")
  rm -f "$jar"
  local url=${final#* }
  local code=${final%% *} ok="200"
  [[ "$client" == "kibana-proxy" ]] && ok="200 502 503"
  if [[ "$url" == "${KEYCLOAK_URL}"* ]]; then echo "stayed-at-keycloak"
  elif [[ " $ok " == *" $code "* ]]; then echo "inside($code)"
  else echo "error($code)"; fi
}

echo "== Keycloak gate (browser sign-in per tool client) =="
row Client User Expected Actual Result
for client in grafana kafka-ui kibana-proxy; do
  for user in customer1 manager1 admin1; do
    actual=$(browser_login "$client" "$user" "${PASSWORDS[$user]}")
    if [[ "$actual" == "${EXPECT[$user]}" ]]; then res=PASS; else res=FAIL; fail=1; fi
    row "$client" "$user" "${EXPECT[$user]}" "$actual" "$res"
  done
done

if [[ "$SKIP_TOOLS" != "true" ]]; then
  echo
  echo "== Tool front doors (no sign-in must lead to Keycloak or be refused) =="
  row Tool - Expected Actual Result
  for client in grafana kafka-ui kibana-proxy; do
    final=$(curl -s -o /dev/null -L --max-redirs 6 -w '%{http_code} %{url_effective}' "${TOOL_URL[$client]}" || true)
    code=${final%% *}; url=${final#* }
    if [[ "$url" == "${KEYCLOAK_URL}"* || "$code" == "401" || "$code" == "403" ]]; then res=PASS; else res=FAIL; fail=1; fi
    row "$client" "-" "keycloak" "${code}" "$res"
  done
fi

if [[ "$SKIP_TOOLS" != "true" ]]; then
  echo
  echo "== Round trip through each tool =="
  row Tool User Expected Actual Result
  for client in grafana kafka-ui kibana-proxy; do
    for user in admin1 customer1; do
      actual=$(tool_round_trip "$client" "$user" "${PASSWORDS[$user]}")
      if [[ "$user" == "admin1" && "$actual" == inside* ]]; then res=PASS
      elif [[ "$user" != "admin1" && "$actual" != inside* ]]; then res=PASS
      else res=FAIL; fail=1; fi
      row "$client" "$user" "$([[ $user == admin1 ]] && echo inside || echo refused)" "$actual" "$res"
    done
  done
fi

echo
if [[ "$fail" -eq 0 ]]; then echo "ALL CHECKS PASSED."; else echo "SOME CHECKS FAILED."; exit 1; fi
