#!/usr/bin/env bash
# Generate a self-signed development TLS certificate and apply it as Secret nginx-tls
# in the gateway namespace. Certificates are created in a temporary directory and never
# committed to the repository.
set -euo pipefail

if ! command -v kubectl >/dev/null 2>&1; then
  SUDO=sudo
  if [ "$(id -u)" -eq 0 ]; then SUDO=; fi
  kubectl() {
    $SUDO k3s kubectl "$@"
  }
fi

tmpdir=$(mktemp -d)
trap 'rm -rf "$tmpdir"' EXIT

openssl req -x509 -nodes -days 365 -newkey rsa:2048 \
  -keyout "$tmpdir/tls.key" \
  -out "$tmpdir/tls.crt" \
  -subj "/CN=localhost" \
  -addext "subjectAltName=DNS:localhost,IP:127.0.0.1" >/dev/null 2>&1

kubectl create namespace gateway --dry-run=client -o yaml | kubectl apply -f -
kubectl -n gateway create secret tls nginx-tls \
  --cert="$tmpdir/tls.crt" \
  --key="$tmpdir/tls.key" \
  --dry-run=client -o yaml | kubectl apply -f -

echo "Applied TLS Secret nginx-tls in namespace gateway."
