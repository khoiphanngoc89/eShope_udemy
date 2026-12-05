# eShop

Local .NET 10 e-commerce backend. Today it has one service, **Catalog**: create, import, update, get and search products.

## Architecture

![eShop architecture: client, Catalog API with write, read and search indexer, PostgreSQL, Elasticsearch, Kafka and observability](docs/diagrams/architecture-overview.svg)

| Concern | Design |
|---------|--------|
| API style | Carter modules, one folder per feature under [Products/](src/Services/eShop.Catalog.Api/Products/) |
| Commands and queries | MediatR, with logging and validation behaviors |
| Writes | handler → `CatalogUnitOfWork` → repository (`IProductRepository`) → PostgreSQL 16.15 through Marten |
| Reads | handler → search store → Elasticsearch index `catalog-products` |
| Search sync | Debezium streams `mt_doc_product` to Kafka (`eshop.catalog.sync`); an indexer in Catalog.Api updates Elasticsearch |
| Observability | Serilog and OpenTelemetry → OTLP → Grafana LGTM; Error/Fatal logs also go to Elasticsearch `catalog-app-logs` |

Reads are eventually consistent: a saved product is readable only after search sync. If Elasticsearch is down, `GET` returns `503` while create, update and import still work. Telemetry export is fail-open.

| Project | Role |
|---------|------|
| [BuildingBlock.Core](src/BuildingBlocks/BuildingBlock.Core/) | Shared CQRS markers and behaviors, Carter registration, repository and unit of work, search store and indexer |
| [BuildBlock.Logging](src/BuildingBlocks/BuildBlock.Logging/) | Shared Serilog and OTLP logging |
| [eShop.Catalog.Api](src/Services/eShop.Catalog.Api/) | Catalog HTTP API |

Detailed component diagram and data access rules: [Catalog README](src/Services/eShop.Catalog.Api/README.md#architecture).

## Run locally

The project runs on **k3s in Ubuntu on WSL2**. Docker is not needed.

**1. Set up once.** If Ubuntu is not installed yet, run this in Windows PowerShell:

```powershell
wsl --install -d Ubuntu
```

Then follow the [one-time setup](docs/local-k8s.md#one-time-setup): enable systemd, install k3s and install the .NET 10 SDK inside Ubuntu.

**2. Run.** Pick one terminal.

From **Windows PowerShell**, in the repository root:

```powershell
cd C:\Khoi\Rider\eShop                               # your clone path
.\deploy\k8s\deploy-local.ps1                       # add -Distro <name> if your distribution is not Ubuntu
```

From **Ubuntu (WSL2)**:

```bash
cd /mnt/c/Khoi/Rider/eShop                          # your clone path
bash deploy/k8s/deploy-local.sh
```

Both do the same thing: the PowerShell script runs the Bash script inside WSL2. It starts k3s, builds the Catalog image and imports it, deploys every service, restarts Catalog, waits for the rollouts and forwards the ports to localhost. It may ask for your Ubuntu `sudo` password. Run it again after you change code or YAML.

Each step shows a spinner with the elapsed seconds, then `[ OK ]` or `[FAIL]`. A failed step prints its log. To see the full output as it happens, run `VERBOSE=1 bash deploy/k8s/deploy-local.sh` in Ubuntu.

**3. Open.** Keep the terminal running while you use these:

| Open | URL |
|------|-----|
| Swagger | http://localhost:5000/swagger |
| Grafana (admin / admin) | http://localhost:3000 |
| Kafka UI | http://localhost:8080 |
| Kibana | http://localhost:5601 |

**4. Stop.** Press Ctrl+C to end the port forwards. The services keep running until you stop k3s.

From Windows PowerShell:

```powershell
wsl -d Ubuntu -u root systemctl stop k3s
```

From Ubuntu (WSL2):

```bash
sudo systemctl stop k3s
```

Database data is kept. To run the steps by hand, check the cluster or troubleshoot, see [docs/local-k8s.md](docs/local-k8s.md).

## Run the tests

No cluster or database is needed:

```bash
dotnet test eShop.slnx
```

## Documentation

| Topic | Where |
|-------|-------|
| API, configuration, data access, architecture | [Catalog README](src/Services/eShop.Catalog.Api/README.md) |
| Deploy, redeploy, check, stop, Compose, troubleshooting | [docs/local-k8s.md](docs/local-k8s.md) |
| Logs, metrics, traces | [docs/observability.md](docs/observability.md) |
| NuGet packages and versions | [docs/packages.md](docs/packages.md) |
| Feature specs | [docs/specs.md](docs/specs.md) |

## Project layout

```
eShop.slnx
src/
  BuildingBlocks/
    BuildingBlock.Core/     CQRS, Carter, repository / unit of work, search
    BuildBlock.Logging/     Serilog + OTLP; AddAppLogging()
  Services/
    eShop.Catalog.Api/      HTTP API, Marten, product create/update/import/get/browse
tests/                      Isolated suites (no live Postgres, no Grafana)
deploy/
  compose.yaml              Service names and images
  compose.override.yaml     Ports, env, healthchecks, Catalog build
  k8s/                      k3s kustomize (catalog + search + viewer)
  prometheus/               Extended LGTM Prometheus scrape (ES + Kafka exporters)
  grafana/provisioning/     Ops/Infra + Log/App dashboards and alerts
docs/                       Guides and editable draw.io diagrams
specs/                      Feature specs, plans, contracts (git-ignored)
```

New production C# should follow an existing spec (or a new one) and TDD.
