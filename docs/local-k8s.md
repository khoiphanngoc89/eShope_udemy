# Run locally on k3s (WSL2)

Deploy, connect, redeploy, check and stop the local stack. Overview: [repository README](../README.md). Logs, metrics and traces: [observability](observability.md).

## Service URLs

| Service | Port-forward or Compose | k3s NodePort | In-stack | Sign-in / notes |
|---------|-------------------------|--------------|----------|-----------------|
| Catalog / Swagger | http://localhost:5000 | `http://<wsl-ip>:30050` | `catalogapi:8080` | no auth |
| Grafana (`lgtm`) | http://localhost:3000 | `http://<wsl-ip>:30000` | `lgtm:3000` | admin / admin |
| Grafana Ops/Infra | http://localhost:3000/d/eshop-ops-infra/ops-infra | `http://<wsl-ip>:30000/d/eshop-ops-infra/ops-infra` | | product-stack health, CPU, RAM |
| Kafka UI | http://localhost:8080 | `http://<wsl-ip>:30080` | | filter topics `eshop.catalog.sync` |
| Kibana | http://localhost:5601 | `http://<wsl-ip>:30561` | | data view `catalog-products` |
| PostgreSQL (`catalogdb`) | `localhost:5432` | host `<wsl-ip>`, port `30432` | `catalogdb:5432` | database / user / password `catalog` |
| Elasticsearch | http://localhost:9200 | | `elasticsearch:9200` | |
| Debezium Connect | http://localhost:8083 | | | |
| OTLP HTTP / gRPC | `localhost:4318` / `localhost:4317` | | `lgtm:4318` / `lgtm:4317` | |
| Elasticsearch exporter | http://localhost:9114/metrics | | | `elasticsearch_cluster_health_` series |
| Kafka exporter | http://localhost:9308/metrics | | | `kafka_brokers`, topic, lag |
| Postgres exporter | http://localhost:9187/metrics | | | `pg_up` |
| cadvisor | http://localhost:8081 | | | |

How to reach them on k3s: [Connect](#connect). PostgreSQL uses local-development credentials with TLS off.

## k3s cluster

Official local cluster is **k3s in Ubuntu on WSL2** (containerd). Docker, Podman, minikube, k3d, kind, and Docker Desktop Kubernetes are not required. Compose files stay; running compose is not required.

All commands below are run **inside Ubuntu WSL**, from the repo root (example: `/mnt/c/Khoi/Rider/eShop`). If `kubectl` is not on your PATH, use `sudo k3s kubectl` instead.

- [One-time setup](#one-time-setup)
- [Build and import the Catalog image](#build-and-import-the-catalog-image)
- [Deploy all services](#deploy-all-services)
- [Connect](#connect)
- [Redeploy Catalog (code changes)](#redeploy-catalog-code-changes)
- [Redeploy all services (YAML changes)](#redeploy-all-services-yaml-changes)
- [Check Kubernetes](#check-kubernetes)
- [Stop](#stop)

**One command** (after the one-time setup): build and import the Catalog image, deploy every service, restart Catalog, wait, then port-forward to localhost. Ctrl+C stops the forwards.

In Ubuntu WSL:

```bash
bash deploy/k8s/deploy-local.sh
```

In Windows PowerShell (runs the same script inside WSL; add `-Distro <name>` if your distribution is not `Ubuntu`):

```powershell
.\deploy\k8s\deploy-local.ps1
```

### One-time setup

Enable systemd if `systemctl` is missing. In Ubuntu:

```bash
sudo tee /etc/wsl.conf >/dev/null <<'EOF'
[boot]
systemd=true
EOF
```

Then from **Windows**: `wsl --shutdown`. Open Ubuntu again.

Install k3s:

```bash
curl -sfL https://get.k3s.io | INSTALL_K3S_EXEC="--disable traefik --disable servicelb" sh -
```

Install the .NET 10 SDK if `dotnet` is not found:

```bash
curl -fsSL https://dot.net/v1/dotnet-install.sh | bash /dev/stdin --channel 10.0
echo 'export DOTNET_ROOT=$HOME/.dotnet' >> ~/.bashrc
echo 'export PATH=$PATH:$HOME/.dotnet:$HOME/.dotnet/tools' >> ~/.bashrc
source ~/.bashrc
dotnet --version
```

Optional, so you can type `kubectl`:

```bash
mkdir -p ~/.kube
sudo k3s kubectl config view --raw > ~/.kube/config
sudo chmod 644 /etc/rancher/k3s/k3s.yaml
export KUBECONFIG=/etc/rancher/k3s/k3s.yaml
```

### Build and import the Catalog image

No Docker is needed. `dotnet publish` writes the tar next to the Catalog project, not the repo root.

```bash
cd /mnt/c/Khoi/Rider/eShop

dotnet publish src/Services/eShop.Catalog.Api/eShop.Catalog.Api.csproj \
  -c Release \
  /t:PublishContainer \
  /p:ContainerRepository=eshop-catalog-api \
  /p:ContainerImageTag=local \
  /p:ContainerArchiveOutputPath=./eshop-catalog-api-local.tar

sudo k3s ctr images import src/Services/eShop.Catalog.Api/eshop-catalog-api-local.tar
# image name: eshop-catalog-api:local
```

First-time import only. After Catalog code changes, use [Redeploy Catalog](#redeploy-catalog-code-changes) — the same tag with `imagePullPolicy: Never` does not restart the pod.

### Deploy all services

`kubectl apply -k deploy/k8s` creates every compose identity. Catalog Ready is store-only (`catalogdb` then `catalogapi`). Wait the rest if you want search and viewer up, not to make Catalog Ready.

| Namespace | Service | Kind |
|-----------|---------|------|
| `catalog` | `catalogdb` | Deployment |
| `catalog` | `catalogapi` | Deployment |
| `search` | `elasticsearch` | Deployment |
| `search` | `kafka` | Deployment |
| `search` | `connect` | Deployment |
| `search` | `connect-register` | Job |
| `search` | `kibana` | Deployment |
| `search` | `kafka-ui` | Deployment |
| `viewer` | `lgtm` | Deployment |
| `viewer` | `log-collector` | Deployment |
| `viewer` | `postgres-exporter` | Deployment |
| `viewer` | `elasticsearch-exporter` | Deployment |
| `viewer` | `kafka-exporter` | Deployment |
| `viewer` | `cadvisor` | Deployment |

Inside Ubuntu:

```bash
cd /mnt/c/Khoi/Rider/eShop
sudo systemctl start k3s
kubectl apply -f deploy/k8s/namespace.yaml
kubectl apply -k deploy/k8s

kubectl -n catalog rollout status deploy/catalogdb
kubectl -n catalog rollout status deploy/catalogapi

kubectl -n search rollout status deploy/elasticsearch
kubectl -n search rollout status deploy/kafka
kubectl -n search rollout status deploy/connect
kubectl -n search rollout status deploy/kibana
kubectl -n search rollout status deploy/kafka-ui
kubectl -n search wait --for=condition=complete job/connect-register --timeout=300s

kubectl -n viewer rollout status deploy/lgtm
kubectl -n viewer rollout status deploy/log-collector
kubectl -n viewer rollout status deploy/postgres-exporter
kubectl -n viewer rollout status deploy/elasticsearch-exporter
kubectl -n viewer rollout status deploy/kafka-exporter
kubectl -n viewer rollout status deploy/cadvisor

sudo k3s kubectl get pods -A
```

<details>
<summary>Same steps from Windows Git Bash</summary>

From Windows Git Bash (if `sudo` waits for a password, run as root):

```bash
wsl.exe -d Ubuntu -u root -- bash -lc 'cd /mnt/c/Khoi/Rider/eShop
set -e
systemctl start k3s
k3s kubectl apply -f deploy/k8s/namespace.yaml
k3s kubectl apply -k deploy/k8s
k3s kubectl -n catalog rollout status deploy/catalogdb
k3s kubectl -n catalog rollout status deploy/catalogapi
k3s kubectl -n search rollout status deploy/elasticsearch
k3s kubectl -n search rollout status deploy/kafka
k3s kubectl -n search rollout status deploy/connect
k3s kubectl -n search rollout status deploy/kibana
k3s kubectl -n search rollout status deploy/kafka-ui
k3s kubectl -n search wait --for=condition=complete job/connect-register --timeout=300s
k3s kubectl -n viewer rollout status deploy/lgtm
k3s kubectl -n viewer rollout status deploy/log-collector
k3s kubectl -n viewer rollout status deploy/postgres-exporter
k3s kubectl -n viewer rollout status deploy/elasticsearch-exporter
k3s kubectl -n viewer rollout status deploy/kafka-exporter
k3s kubectl -n viewer rollout status deploy/cadvisor
k3s kubectl get pods -A
'
```

</details>

Official apply hosts namespaces `catalog`, `search`, and `viewer`. Catalog HTTP works after the two catalog rollouts even if search or viewer is still starting.

### Connect

#### Port-forward to localhost

NodePort cannot be `5000` (Kubernetes NodePort range is 30000–32767), so the host URL is port-forward. Leave this terminal open:

```bash
bash deploy/k8s/port-forward-localhost.sh
# uses sudo k3s kubectl if kubectl is not on PATH
```

Or Catalog only: `kubectl -n catalog port-forward svc/catalogapi 5000:8080`.

The script opens the localhost addresses listed in [Service URLs](#service-urls) on Windows (it binds `--address 0.0.0.0`). Ctrl+C stops every forward.

Catalog create / get-by-id work as soon as `catalogapi` is `1/1`, even if Kafka or Grafana is not Ready.

After `lgtm` and the metric exporters have been Ready about one minute (search may still be starting), open Ops/Infra (`http://localhost:3000/d/eshop-ops-infra/ops-infra`, admin / admin). Store, Catalog.Api, Kafka, connector, search index, Kibana, Kafka UI, and exporters must appear: Ready = healthy with samples; not-ready or stopped = not healthy. Empty panels are a defect. Collector and Grafana need not appear. If Windows `localhost` fails, use `127.0.0.1`. Create and get-by-id still succeed if that metrics path is down.

#### NodePort (without the script)

Grafana, Kafka UI, Kibana, Catalog, and Postgres publish NodePorts. Those stay reachable after you close the port-forward script. Kubernetes NodePort cannot be `5000` or `5432`, so Catalog is `:30050` and Postgres is `:30432`.

**`EXTERNAL-IP` stays `<none>`.** That column is for LoadBalancer. This cluster installed k3s with `--disable servicelb`, so nothing assigns an External-IP. ClusterIP never gets one either. That is expected. You do **not** wait for an External-IP.

Access is **WSL IP + NodePort** (same idea as Grafana `:30000`).

Apply if you have not already, then read the NodePort column:

```bash
sudo k3s kubectl apply -k deploy/k8s
sudo k3s kubectl -n catalog get svc catalogapi catalogdb
```

Expect `8080:30050/TCP` and `5432:30432/TCP`. `EXTERNAL-IP` is still `<none>`.

In WSL, get the Ubuntu address:

```bash
hostname -I | awk '{print $1}'
```

On Windows, open that IP (not `localhost`) with the NodePort addresses in [Service URLs](#service-urls).

`localhost:5000` still needs the port-forward script. Optional Catalog-only tunnel (leave it running):

```bash
sudo k3s kubectl -n catalog port-forward svc/catalogapi 5000:8080 --address 0.0.0.0
```

### Redeploy Catalog (code changes)

Publish, import `eshop-catalog-api:local`, then **restart** Catalog. Git Bash treats `/t:` and `/p:` as paths, so these scripts use `-t:` and `-p:`. Ubuntu bash accepts both.

Inside Ubuntu:

```bash
cd /mnt/c/Khoi/Rider/eShop

dotnet publish src/Services/eShop.Catalog.Api/eShop.Catalog.Api.csproj \
  -c Release \
  -t:PublishContainer \
  -p:ContainerRepository=eshop-catalog-api \
  -p:ContainerImageTag=local \
  -p:ContainerArchiveOutputPath=./eshop-catalog-api-local.tar

sudo k3s ctr images import src/Services/eShop.Catalog.Api/eshop-catalog-api-local.tar
sudo k3s kubectl -n catalog rollout restart deploy/catalogapi
sudo k3s kubectl -n catalog rollout status deploy/catalogapi
```

<details>
<summary>Same steps from Windows Git Bash</summary>

From Windows Git Bash (if `sudo` waits for a password, run k3s as root — no `sudo`):

```bash
cd /c/Khoi/Rider/eShop

dotnet publish src/Services/eShop.Catalog.Api/eShop.Catalog.Api.csproj \
  -c Release \
  -t:PublishContainer \
  -p:ContainerRepository=eshop-catalog-api \
  -p:ContainerImageTag=local \
  -p:ContainerArchiveOutputPath=./eshop-catalog-api-local.tar

wsl.exe -d Ubuntu -u root -- bash -lc \
  'k3s ctr images import /mnt/c/Khoi/Rider/eShop/src/Services/eShop.Catalog.Api/eshop-catalog-api-local.tar'
wsl.exe -d Ubuntu -u root -- bash -lc \
  'k3s kubectl -n catalog rollout restart deploy/catalogapi && k3s kubectl -n catalog rollout status deploy/catalogapi --timeout=180s'
```

</details>

Expect Catalog `1/1`. Then `GET http://<wsl-ip>:30050/products?pageNumber=1&pageSize=10`.

### Redeploy all services (YAML changes)

Does **not** rebuild Catalog code (see [Redeploy Catalog](#redeploy-catalog-code-changes)). Apply manifests, restart every Deployment, recreate the register Job:

```bash
cd /mnt/c/Khoi/Rider/eShop
kubectl apply -f deploy/k8s/namespace.yaml
kubectl apply -k deploy/k8s

kubectl -n catalog rollout restart deploy/catalogdb
kubectl -n catalog rollout restart deploy/catalogapi
kubectl -n search rollout restart deploy/elasticsearch
kubectl -n search rollout restart deploy/kafka
kubectl -n search rollout restart deploy/connect
kubectl -n search rollout restart deploy/kibana
kubectl -n search rollout restart deploy/kafka-ui
kubectl -n viewer rollout restart deploy/lgtm
kubectl -n viewer rollout restart deploy/log-collector
kubectl -n viewer rollout restart deploy/postgres-exporter
kubectl -n viewer rollout restart deploy/elasticsearch-exporter
kubectl -n viewer rollout restart deploy/kafka-exporter
kubectl -n viewer rollout restart deploy/cadvisor

kubectl -n search delete job connect-register --ignore-not-found
kubectl apply -k deploy/k8s

kubectl -n catalog rollout status deploy/catalogdb
kubectl -n catalog rollout status deploy/catalogapi
kubectl -n search rollout status deploy/elasticsearch
kubectl -n search rollout status deploy/kafka
kubectl -n search rollout status deploy/connect
kubectl -n search rollout status deploy/kibana
kubectl -n search rollout status deploy/kafka-ui
kubectl -n search wait --for=condition=complete job/connect-register --timeout=300s
kubectl -n viewer rollout status deploy/lgtm
kubectl -n viewer rollout status deploy/log-collector
kubectl -n viewer rollout status deploy/postgres-exporter
kubectl -n viewer rollout status deploy/elasticsearch-exporter
kubectl -n viewer rollout status deploy/kafka-exporter
kubectl -n viewer rollout status deploy/cadvisor
```

<details>
<summary>Same steps from Windows Git Bash</summary>

From Windows Git Bash:

```bash
wsl.exe -d Ubuntu -u root -- bash -lc 'cd /mnt/c/Khoi/Rider/eShop
set -e
k3s kubectl apply -f deploy/k8s/namespace.yaml
k3s kubectl apply -k deploy/k8s
k3s kubectl -n catalog rollout restart deploy/catalogdb
k3s kubectl -n catalog rollout restart deploy/catalogapi
k3s kubectl -n search rollout restart deploy/elasticsearch
k3s kubectl -n search rollout restart deploy/kafka
k3s kubectl -n search rollout restart deploy/connect
k3s kubectl -n search rollout restart deploy/kibana
k3s kubectl -n search rollout restart deploy/kafka-ui
k3s kubectl -n viewer rollout restart deploy/lgtm
k3s kubectl -n viewer rollout restart deploy/log-collector
k3s kubectl -n viewer rollout restart deploy/postgres-exporter
k3s kubectl -n viewer rollout restart deploy/elasticsearch-exporter
k3s kubectl -n viewer rollout restart deploy/kafka-exporter
k3s kubectl -n viewer rollout restart deploy/cadvisor
k3s kubectl -n search delete job connect-register --ignore-not-found
k3s kubectl apply -k deploy/k8s
k3s kubectl get pods -A
'
```

</details>

### Check Kubernetes

All in Ubuntu WSL. If `kubectl` is on PATH, drop `sudo k3s`. Catalog Ready is store-only; search and viewer can still be starting.

Cluster and pods:

```bash
sudo systemctl is-active k3s
sudo k3s kubectl get pods -A
sudo k3s kubectl get pods,svc -n catalog
sudo k3s kubectl get pods,svc -n search
sudo k3s kubectl get pods,svc -n viewer
```

Expect catalog `catalogdb` and `catalogapi` `1/1`. Search/viewer may still be `0/1` or `Init`.

Rollout status: use the `rollout status` commands in [Deploy all services](#deploy-all-services) (prefix `sudo k3s` if needed).

Services, NodePorts, PVC, image:

```bash
sudo k3s kubectl -n catalog get svc catalogapi catalogdb
sudo k3s kubectl -n catalog get pvc catalogdb-data
sudo k3s ctr images ls | grep eshop-catalog
```

Expect `8080:30050/TCP`, `5432:30432/TCP`, PVC `Bound`, image `eshop-catalog-api:local`. `EXTERNAL-IP` stays `<none>`.

Not Ready, events, logs:

```bash
sudo k3s kubectl get events -A --sort-by=.lastTimestamp | tail -30
sudo k3s kubectl -n catalog describe pod -l app=catalogapi
sudo k3s kubectl -n catalog logs -l app=catalogapi --tail=50
sudo k3s kubectl -n search logs job/connect-register --tail=50
sudo k3s kubectl -n search describe pod -l app=connect
```

Catalog store (Postgres) and search index (Elasticsearch):

```bash
sudo k3s kubectl -n catalog exec deploy/catalogdb -- \
  psql -U catalog -d catalog -c "\dt"
sudo k3s kubectl -n catalog exec deploy/catalogdb -- \
  psql -U catalog -d catalog -c "SELECT count(*) FROM mt_doc_product;"
sudo k3s kubectl -n search exec deploy/elasticsearch -- \
  curl -sS "http://localhost:9200/_cat/indices?v"
```

Empty PVC: no `mt_doc_product` until Catalog starts (or first write). Browse reads Elasticsearch `catalog-products`, not Postgres.

Catalog HTTP (WSL IP + NodePort, no port-forward):

```bash
hostname -I | awk '{print $1}'
curl -sS "http://<wsl-ip>:30050/products?pageNumber=1&pageSize=10"
```

### Stop

**Ordinary stop:** Ctrl+C the port-forward, then `sudo systemctl stop k3s`. PVC `catalogdb-data` stays. Compose files stay.

**Destructive stop** (empty cluster store): `kubectl delete pvc catalogdb-data -n catalog`. Do not delete `deploy/compose.yaml`.

Isolated `dotnet test` does not start k3s.

## Run with Compose (optional)

Compose files in `deploy/` stay as the service identity list. Running compose is not required. The official local run is [k3s in Ubuntu](#k3s-cluster).

From the repo root, the compose files still describe this stack:

```bash
# Store only
docker compose -f deploy/compose.yaml -f deploy/compose.override.yaml up -d --wait catalogdb

# Catalog.Api (starts catalogdb; Grafana not required)
docker compose -f deploy/compose.yaml -f deploy/compose.override.yaml up -d --wait catalogapi

# Search sync (Kafka, Debezium, Elasticsearch, Kafka UI, Kibana). Catalog starts without these.
# connect-register POSTs deploy/debezium/catalog-product-connector.json after Catalog created mt_doc_product.
docker compose -f deploy/compose.yaml -f deploy/compose.override.yaml up -d --wait kafka connect elasticsearch kibana kafka-ui connect-register

# Grafana / Loki / OTLP + cluster metrics (optional; Catalog does not require these)
docker compose -f deploy/compose.yaml -f deploy/compose.override.yaml up -d --wait \
  catalogdb postgres-exporter cadvisor elasticsearch elasticsearch-exporter \
  kafka kafka-exporter lgtm

# Loki process logs via Alloy (optional; Catalog and Kafka do not require log-collector)
docker compose -f deploy/compose.yaml -f deploy/compose.override.yaml up -d --wait \
  catalogdb postgres-exporter cadvisor lgtm kafka catalogapi log-collector
```

`--wait` returns only when healthchecks pass.

**Stop:** `docker compose ... stop` or `down` without `-v`. `down -v` deletes volume `catalog-pgdata`.

Open a database shell on the Compose store:

```bash
docker exec -it eshop_catalog_db psql -U catalog -d catalog
```

## Troubleshooting

### Browse empty while Postgres has products

First time (empty PVC): Postgres **auto create**s database `catalog` (`POSTGRES_DB`). Catalog then applies Marten schema (`public.mt_doc_product`) because Kafka is set. **Then** Debezium Connect starts and `connect-register` POSTs the connector.

`GET /products` and `GET /products/{id}` both read Elasticsearch `catalog-products`, not `mt_doc_product`. If Debezium registered **before** Marten created that table, the publication is empty and **no Kafka events fire**. Browse stays empty and get-by-id is 404 until sync runs; Postgres may still have the rows.

Re-snapshot the 46 (or any) existing rows — in WSL:

```bash
# Connect API (script or one-shot)
sudo k3s kubectl -n search port-forward svc/connect 8083:8083 --address 0.0.0.0
```

Other terminal:

```bash
curl -sS http://127.0.0.1:8083/connectors/eshop-catalog-product/status
curl -sS -X DELETE http://127.0.0.1:8083/connectors/eshop-catalog-product

sudo k3s kubectl -n catalog exec deploy/catalogdb -- \
  psql -U catalog -d catalog -c "SELECT slot_name, active FROM pg_replication_slots;"
sudo k3s kubectl -n catalog exec deploy/catalogdb -- \
  psql -U catalog -d catalog -c "SELECT pubname FROM pg_publication;"
sudo k3s kubectl -n catalog exec deploy/catalogdb -- \
  psql -U catalog -d catalog -c "SELECT * FROM pg_publication_tables;"

sudo k3s kubectl -n catalog exec deploy/catalogdb -- \
  psql -U catalog -d catalog -c "SELECT pg_drop_replication_slot('eshop_catalog_sync');"
sudo k3s kubectl -n catalog exec deploy/catalogdb -- \
  psql -U catalog -d catalog -c "DROP PUBLICATION IF EXISTS dbz_publication;"

sudo k3s kubectl -n search delete job connect-register
sudo k3s kubectl apply -k deploy/k8s
sudo k3s kubectl -n search logs job/connect-register --follow
```

Expect connector `RUNNING`, then:

```bash
curl -sS http://<wsl-ip>:30050/products?pageNumber=1\&pageSize=10
```

`connect-register` now waits until `public.mt_doc_product` exists before it POSTs the connector.
