#!/usr/bin/env bash
# Build the Catalog image, import it into k3s, deploy the stack, forward to localhost.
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

run_step "Start k3s" $SUDO systemctl start k3s

run_step "Publish the Catalog image" dotnet publish src/Services/eShop.Catalog.Api/eShop.Catalog.Api.csproj -c Release \
  -t:PublishContainer -p:ContainerRepository=eshop-catalog-api -p:ContainerImageTag=local \
  -p:ContainerArchiveOutputPath=./eshop-catalog-api-local.tar

run_step "Import the image into k3s" $SUDO k3s ctr images import src/Services/eShop.Catalog.Api/eshop-catalog-api-local.tar

run_step "Apply namespace manifest" kube apply -f deploy/k8s/namespace.yaml
run_step "Apply stack manifests" kube apply -k deploy/k8s

# Same image tag with imagePullPolicy: Never does not restart the pod by itself.
run_step "Restart Catalog" kube -n catalog rollout restart deploy/catalogapi
run_step "Wait for Catalog database" kube -n catalog rollout status deploy/catalogdb --timeout=300s
run_step "Wait for Catalog API" kube -n catalog rollout status deploy/catalogapi --timeout=300s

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
