#!/usr/bin/env bash
# Forward cluster Services to the same localhost ports as compose.
# Run from WSL2 after the stack is Ready. Ctrl+C stops every forward.
set -euo pipefail

if ! command -v kubectl >/dev/null 2>&1; then
  kubectl() {
    sudo k3s kubectl "$@"
  }
fi

ADDRESS="${ADDRESS:-0.0.0.0}"

cleanup() {
  jobs -pr | xargs -r kill 2>/dev/null || true
}
trap cleanup EXIT INT TERM

# Stop forwards left by an earlier run (or a second terminal), otherwise every port below
# fails with "address already in use". Killing the old script runs its cleanup trap too.
for old in $(pgrep -f 'port-forward-localhost.sh' || true); do
  [ "$old" = "$$" ] || kill "$old" 2>/dev/null || true
done
pkill -f 'kubectl.* port-forward' 2>/dev/null || true
sleep 1

echo "forwarding to ${ADDRESS} (Ctrl+C stops all)"

# stdout is dropped to hide "Handling connection for <port>"; errors still print on stderr.
kubectl -n gateway port-forward svc/nginx 8088:8080 --address "${ADDRESS}" >/dev/null &
kubectl -n gateway port-forward svc/nginx 8443:8443 --address "${ADDRESS}" >/dev/null &
kubectl -n catalog port-forward svc/catalogdb 5432:5432 --address "${ADDRESS}" >/dev/null &
kubectl -n search port-forward svc/kafka 9092:9092 --address "${ADDRESS}" >/dev/null &
kubectl -n search port-forward svc/connect 8083:8083 --address "${ADDRESS}" >/dev/null &
kubectl -n search port-forward svc/elasticsearch 9200:9200 --address "${ADDRESS}" >/dev/null &
kubectl -n search port-forward svc/oauth2-proxy-kibana 5601:4180 --address "${ADDRESS}" >/dev/null &
kubectl -n search port-forward svc/kafka-ui 8080:8080 --address "${ADDRESS}" >/dev/null &
kubectl -n viewer port-forward svc/lgtm 3000:3000 4317:4317 4318:4318 --address "${ADDRESS}" >/dev/null &
kubectl -n viewer port-forward svc/postgres-exporter 9187:9187 --address "${ADDRESS}" >/dev/null &
kubectl -n viewer port-forward svc/elasticsearch-exporter 9114:9114 --address "${ADDRESS}" >/dev/null &
kubectl -n viewer port-forward svc/kafka-exporter 9308:9308 --address "${ADDRESS}" >/dev/null &
kubectl -n viewer port-forward svc/cadvisor 8081:8080 --address "${ADDRESS}" >/dev/null &

# Development administration only: Keycloak's admin API is not routed through the gateway.
if [[ "${ADMIN_PORT_FORWARD:-false}" == "true" ]]; then
  kubectl -n identity port-forward svc/keycloak 8180:8080 --address 127.0.0.1 >/dev/null &
  echo "Keycloak admin (development only): http://localhost:8180/auth"
fi

cat <<'EOF'

localhost (same ports as compose):
  API Gateway      http://localhost:8088
  API Gateway TLS  https://localhost:8443
  Keycloak         http://localhost:8088/auth
  Catalog docs     http://localhost:8088/api/catalog/docs
  Grafana          http://localhost:3000   (Keycloak sign-in as Administrator: admin1 / Dev-admin1!)
  Kafka UI         http://localhost:8080   (Keycloak sign-in as Administrator: admin1 / Dev-admin1!)
  Kibana           http://localhost:5601   (signs in through Keycloak)
  Connect          http://localhost:8083
  Elasticsearch    http://localhost:9200
  Postgres         localhost:5432
  Kafka            localhost:9092
  postgres-exp     http://localhost:9187/metrics
  es-exporter      http://localhost:9114/metrics
  kafka-exporter   http://localhost:9308/metrics
  cadvisor         http://localhost:8081
EOF

wait
