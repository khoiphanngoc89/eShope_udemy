#!/usr/bin/env bash
set -euo pipefail

LOAD_IMAGE="grafana/k6:0.54.0" # pin to verified tag
NAMESPACE=gateway
LOAD_NAME=gateway-rollout-load
TARGET='http://nginx.gateway.svc:8080/api/catalog/products?pageNumber=1&pageSize=10'
LOAD_PID=

source "$(dirname "${BASH_SOURCE[0]}")/dev-token.sh"
TOKEN="$(dev_token)" # catalog reads need a signed-in user

if ! command -v kubectl >/dev/null 2>&1; then
  kubectl() { sudo k3s kubectl "$@"; }
fi

cleanup() {
  if [[ -n "${LOAD_PID:-}" ]]; then
    wait "$LOAD_PID" || true
  fi
  kubectl -n "$NAMESPACE" delete pod "$LOAD_NAME" --ignore-not-found >/dev/null 2>&1 || true
}
trap cleanup EXIT INT TERM

kubectl -n "$NAMESPACE" run "$LOAD_NAME" --image="$LOAD_IMAGE" --restart=Never \
  --labels=role=loadtest --rm -i --quiet --command -- sh -c \
  "cat > /tmp/rollout.js <<'EOF'
import http from 'k6/http';
import { check } from 'k6';
import { Counter } from 'k6/metrics';
const failed = new Counter('gateway_failed_requests');
const requests = new Counter('gateway_total_requests');
export const options = {
  scenarios: { rollout: { executor: 'constant-arrival-rate', rate: 20, timeUnit: '1s', duration: '180s', preAllocatedVUs: 10, maxVUs: 20 } },
  thresholds: { checks: ['rate==1'], gateway_failed_requests: ['count==0'] }
};
export default function () {
  const response = http.get('${TARGET}', { headers: { Authorization: 'Bearer ${TOKEN}' } });
  requests.add(1);
  const body = String(response.body || '');
  const ok = !(response.status === 0 || (response.status >= 502 && (body === '' || body.includes('upstream_'))));
  if (!ok) { failed.add(1); console.log('FAIL status=' + response.status + ' body=' + String(response.body).substr(0,90).replace(/s+/g,' ') + ' at=' + new Date().toISOString().substr(14,9)); }
  check(response, { 'no gateway-generated drop (status 0, or 502+ with empty body or code upstream_*)': () => ok });
}
export function handleSummary(data) {
  const total = data.metrics.gateway_total_requests?.values.count ?? 0;
  const failures = data.metrics.gateway_failed_requests?.values.count ?? 0;
  return { stdout: 'TOTAL_REQUESTS=' + total + '\\nFAILED_REQUESTS=' + failures + '\\n' };
}
EOF
k6 run --summary-trend-stats='avg,min,med,max,p(90),p(95),p(99)' /tmp/rollout.js" &
LOAD_PID=$!

kubectl -n "$NAMESPACE" rollout restart deployment/nginx
kubectl -n "$NAMESPACE" rollout status deployment/nginx --timeout=240s
kubectl -n "$NAMESPACE" rollout restart deployment/apigateway
kubectl -n "$NAMESPACE" rollout status deployment/apigateway --timeout=240s

wait "$LOAD_PID"
LOAD_PID=
echo "Rollout load completed at 20 requests/second. k6 totals above; failed requests must be 0."
