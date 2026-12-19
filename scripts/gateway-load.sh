#!/usr/bin/env bash
set -euo pipefail

LOAD_IMAGE="grafana/k6:0.54.0" # pin to verified tag
NAMESPACE=gateway
TARGET=http://nginx.gateway.svc:8080/api/catalog/products?pageNumber=1\&pageSize=10
MODE=${1:-steady}

source "$(dirname "${BASH_SOURCE[0]}")/dev-token.sh"
TOKEN="$(dev_token)" # catalog reads need a signed-in user

if ! command -v kubectl >/dev/null 2>&1; then
  kubectl() { sudo k3s kubectl "$@"; }
fi

run_k6() {
  local name=$1 vus=$2 rate=$3 duration=$4 url=$5
  kubectl -n "$NAMESPACE" run "$name" --image="$LOAD_IMAGE" --restart=Never \
    --labels=role=loadtest --rm -i --quiet --command -- sh -c \
    "cat > /tmp/load.js <<'EOF'
import http from 'k6/http';
import { check } from 'k6';
export const options = { scenarios: { load: { executor: 'constant-arrival-rate', rate: ${rate}, timeUnit: '1s', duration: '${duration}', preAllocatedVUs: ${vus}, maxVUs: ${vus} } } };
export default function () { const r = http.get('${url}', { headers: { Authorization: 'Bearer ${TOKEN}' } }); check(r, { 'not rate limited (status != 429)': (x) => x.status !== 429 }); }
EOF
k6 run --summary-trend-stats='avg,min,med,max,p(90),p(95),p(99)' /tmp/load.js"
}

case "$MODE" in
  --fairness)
    run_k6 gateway-load-high 20 200 60s "$TARGET" & high_pid=$!
    run_k6 gateway-load-normal 2 5 60s "$TARGET" & normal_pid=$!
    wait "$high_pid"
    wait "$normal_pid"
    ;;
  --raise-limit)
    if ! kubectl -n "$NAMESPACE" get configmap nginx-limits >/dev/null 2>&1; then
      echo "ConfigMap gateway/nginx-limits is not present yet; rate limits arrive in a later phase." >&2
      exit 1
    fi
    ORIGINAL=$(kubectl -n "$NAMESPACE" get configmap nginx-limits -o jsonpath='{.data.limits\.conf}')
    patch_limits() {
      kubectl -n "$NAMESPACE" patch configmap nginx-limits --type merge         -p "$(printf '%s' "$1" | python3 -c 'import json,sys; print(json.dumps({"data":{"limits.conf":sys.stdin.read()}}))')"
    }
    reload_nginx() {
      for pod in $(kubectl -n "$NAMESPACE" get pods -l app=nginx -o name); do kubectl -n "$NAMESPACE" exec "$pod" -- nginx -s reload || true; done
    }
    restore() {
      patch_limits "$ORIGINAL" || true
      for pod in $(kubectl -n "$NAMESPACE" get pods -l app=nginx -o name); do
        for attempt in $(seq 1 90); do
          if kubectl -n "$NAMESPACE" exec "$pod" -- grep -qF "$ORIGINAL" /etc/nginx/limits/limits.conf; then break; fi
          sleep 2
        done
      done
      reload_nginx
    }
    trap restore EXIT INT TERM
    patch_limits 'limit_req_zone $binary_remote_addr zone=api_limit:10m rate=10000r/s;'
    pod=$(kubectl -n "$NAMESPACE" get pods -l app=nginx -o jsonpath='{.items[0].metadata.name}')
    updated=false
    for attempt in $(seq 1 90); do
      if kubectl -n "$NAMESPACE" exec "$pod" -- grep -q '10000r/s' /etc/nginx/limits/limits.conf; then updated=true; break; fi
      sleep 2
    done
    if [[ "$updated" != true ]]; then echo "Timed out waiting for nginx-limits to update in the nginx pod." >&2; exit 1; fi
    reload_nginx
    run_k6 gateway-load-raised "${LOAD_VUS:-20}" "${LOAD_RATE:-1000}" "${LOAD_DURATION:-60s}" "$TARGET"
    ;;
  --baseline)
    cleanup() { kubectl -n catalog delete networkpolicy gateway-load-baseline --ignore-not-found; }
    trap cleanup EXIT INT TERM
    kubectl apply -f - <<'EOF'
apiVersion: networking.k8s.io/v1
kind: NetworkPolicy
metadata:
  name: gateway-load-baseline
  namespace: catalog
spec:
  podSelector:
    matchLabels:
      app: catalogapi
  policyTypes: [Ingress]
  ingress:
    - from:
        - namespaceSelector:
            matchLabels:
              kubernetes.io/metadata.name: gateway
          podSelector:
            matchLabels:
              role: loadtest
      ports:
        - protocol: TCP
          port: 8080
EOF
    run_k6 gateway-load-baseline "${LOAD_VUS:-20}" "${LOAD_RATE:-1000}" "${LOAD_DURATION:-60s}" http://catalogapi.catalog.svc:8080/products?pageNumber=1\&pageSize=10
    ;;
  steady)
    run_k6 gateway-load-steady "${LOAD_VUS:-20}" "${LOAD_RATE:-1000}" "${LOAD_DURATION:-60s}" "$TARGET"
    ;;
  *)
    echo "Usage: $0 [--fairness|--raise-limit|--baseline]" >&2
    exit 2
    ;;
esac
