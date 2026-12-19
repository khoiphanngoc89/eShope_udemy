#!/usr/bin/env bash
# One command for the whole local stack on k3s (WSL2):
#   1. start k3s
#   2. build + import the Catalog and API gateway images (no Docker needed)
#   3. create the secrets the stack needs (nginx TLS cert, tool SSO client secrets)
#      by calling the separate scripts in scripts/ - they stay standalone files
#   4. apply every manifest (catalog, search, viewer, gateway, keycloak dev realm)
#   5. restart Catalog + gateway so they pick up the freshly imported images
#   6. wait for everything to be ready, then port-forward to localhost
# Run from Ubuntu WSL2: bash deploy/k8s/deploy-local.sh   (Ctrl+C stops the forwards)
# From Windows, use deploy-local.ps1 instead.
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/../.."

# ~/.bashrc is not read by scripts, so find a per-user SDK ourselves.
if ! command -v dotnet >/dev/null 2>&1 && [ -x "$HOME/.dotnet/dotnet" ]; then
  export DOTNET_ROOT="$HOME/.dotnet"
  export PATH="$PATH:$DOTNET_ROOT"
fi
command -v dotnet >/dev/null 2>&1 || { echo "dotnet not found. See docs/local-k8s.md (One-time setup)." >&2; exit 1; }
# The secret scripts need openssl (TLS cert, cookie secret) and python3 (read the realm file).
for tool in openssl python3; do
  command -v "$tool" >/dev/null 2>&1 || { echo "$tool not found. Install it: sudo apt-get install -y $tool" >&2; exit 1; }
done

SUDO=sudo
if [ "$(id -u)" -eq 0 ]; then SUDO=; fi
kube() { $SUDO k3s kubectl "$@"; }
step() { printf '\n==> %s\n' "$*"; }

spinner_pid=
step_log=
cleanup() {
  if [ -n "$spinner_pid" ]; then
    kill "$spinner_pid" 2>/dev/null || true
    wait "$spinner_pid" 2>/dev/null || true
    spinner_pid=
  fi
  if [ -n "$step_log" ]; then
    rm -f "$step_log"
    step_log=
  fi
}
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

run_step() {
  local label=$1 rc start elapsed frames='|/-\\' i=0
  shift
  if [ ! -t 1 ] || [ "${VERBOSE:-0}" = 1 ]; then
    step "$label"
    "$@"
    return
  fi

  # Refresh sudo before hiding command output behind the spinner.
  if [ -n "$SUDO" ]; then $SUDO -v; fi
  step_log=$(mktemp)
  start=$SECONDS
  (
    while :; do
      elapsed=$((SECONDS - start))
      printf '\r%s %s (%ss)' "${frames:i%4:1}" "$label" "$elapsed"
      i=$((i + 1))
      sleep 0.1
    done
  ) &
  spinner_pid=$!

  if "$@" >"$step_log" 2>&1; then
    rc=0
  else
    rc=$?
  fi
  kill "$spinner_pid" 2>/dev/null || true
  wait "$spinner_pid" 2>/dev/null || true
  spinner_pid=
  elapsed=$((SECONDS - start))
  if [ "$rc" -eq 0 ]; then
    printf '\r[ OK ] %s (%ss)\n' "$label" "$elapsed"
  else
    printf '\r[FAIL] %s (%ss)\n' "$label" "$elapsed"
    cat "$step_log" >&2
  fi
  rm -f "$step_log"
  step_log=
  return "$rc"
}

# Ask for the password now, not halfway through.
if [ -n "$SUDO" ]; then $SUDO -v; fi

# Clean slate first. A second run, old port-forwards or half-written image tars each make
# this script fail in a confusing way.
step "Clean up the previous run"
for old in $(pgrep -f 'deploy-local\.sh' || true); do
  [ "$old" = "$$" ] || [ "$old" = "$PPID" ] || { echo "stopping earlier deploy (pid $old)"; $SUDO kill "$old" 2>/dev/null || true; }
done
$SUDO pkill -f 'port-forward-localhost\.sh' 2>/dev/null || true
$SUDO pkill -f 'kubectl.* port-forward' 2>/dev/null || true
rm -f src/Services/eShop.Catalog.Api/eshop-catalog-api-local.tar src/Gateways/eShop.ApiGateway/eshop-api-gateway-local.tar
IMG_DIR=${TMPDIR:-/tmp}/eshop-images
rm -rf "$IMG_DIR"
mkdir -p "$IMG_DIR"

run_step "Start k3s" $SUDO systemctl start k3s

run_step "Publish the Catalog image" dotnet publish src/Services/eShop.Catalog.Api/eShop.Catalog.Api.csproj -c Release \
  -t:PublishContainer -p:ContainerRepository=eshop-catalog-api -p:ContainerImageTag=local \
  -p:ContainerArchiveOutputPath="$IMG_DIR/eshop-catalog-api-local.tar"

run_step "Import the image into k3s" $SUDO k3s ctr images import "$IMG_DIR/eshop-catalog-api-local.tar"

# API gateway (YARP) image, same no-Docker route as Catalog. Tars go to the Linux disk, not /mnt/c: writing big files to the Windows mount can fail with ENOMEM.
run_step "Publish the API gateway image" dotnet publish src/Gateways/eShop.ApiGateway/eShop.ApiGateway.csproj -c Release \
  -t:PublishContainer -p:ContainerRepository=eshop-api-gateway -p:ContainerImageTag=local \
  -p:ContainerArchiveOutputPath="$IMG_DIR/eshop-api-gateway-local.tar"

run_step "Import the gateway image into k3s" $SUDO k3s ctr images import "$IMG_DIR/eshop-api-gateway-local.tar"

# Namespaces first: the secrets below live in them.
run_step "Apply namespace manifest" kube apply -f deploy/k8s/namespace.yaml

# nginx mounts Secret nginx-tls. Only create it when missing, so re-running this script
# does not rotate the certificate (nginx would keep serving the old one until restarted).
if kube -n gateway get secret nginx-tls >/dev/null 2>&1; then
  step "TLS certificate nginx-tls already exists, keeping it"
else
  run_step "Create the nginx TLS certificate" bash scripts/gen-dev-cert.sh
fi

# Grafana, Kafka UI and the Kibana oauth2-proxy read their Keycloak client secrets from
# Secrets. The script reads them from the dev realm file and is safe to re-run
# (it keeps the existing Kibana cookie secret).
run_step "Create the tools SSO secrets" bash scripts/gen-tools-secrets.sh

# A Job pod template cannot be changed in place, so drop the old one; apply recreates it.
run_step "Reset connect-register job" kube -n search delete job connect-register --ignore-not-found
run_step "Apply stack manifests" kube apply -k deploy/k8s

# Same image tag with imagePullPolicy: Never does not restart the pod by itself.
run_step "Restart Catalog" kube -n catalog rollout restart deploy/catalogapi
run_step "Restart API gateway" kube -n gateway rollout restart deploy/apigateway
run_step "Wait for Catalog database" kube -n catalog rollout status deploy/catalogdb --timeout=300s
# initdb scripts run only on an empty volume. Re-run ours so an older database gets the
# debezium role and password too (otherwise connect waits forever at its init container).
run_step "Sync Debezium database role" kube -n catalog exec deploy/catalogdb -- sh /docker-entrypoint-initdb.d/01-init-debezium.sh
run_step "Wait for Catalog API" kube -n catalog rollout status deploy/catalogapi --timeout=300s

# Keycloak (SSO) first, then the gateway that validates its tokens, then the nginx edge.
# Keycloak takes a minute or two on a cold start.
run_step "Wait for Keycloak" kube -n identity rollout status deploy/keycloak --timeout=300s
run_step "Wait for API gateway" kube -n gateway rollout status deploy/apigateway --timeout=300s
run_step "Wait for nginx" kube -n gateway rollout status deploy/nginx --timeout=300s

# A forward to a pod that is not ready exits at once, so wait for the rest too.
# A slow search or viewer service does not fail the deploy.
not_ready=0
for ns in search viewer; do
  for deploy in $(kube -n "$ns" get deploy -o name); do
    run_step "Wait for $ns $deploy" kube -n "$ns" rollout status "$deploy" --timeout=300s ||
      { echo "warning: $ns $deploy is not ready" >&2; not_ready=1; }
  done
done
run_step "Wait for connect-register" kube -n search wait --for=condition=complete job/connect-register --timeout=300s ||
  { echo "warning: connect-register has not completed" >&2; not_ready=1; }

kube get pods -A

# A Catalog failure has already stopped the script (set -e).
if [ "$not_ready" -eq 0 ]; then
  printf '\n*** DEPLOY SUCCESS: all services are ready ***\n'
else
  printf '\n*** Catalog deployed, but some services are not ready (see warnings above) ***\n' >&2
fi

step "Forward to localhost"
if [ -n "$SUDO" ]; then $SUDO -v; fi
exec bash deploy/k8s/port-forward-localhost.sh
