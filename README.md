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

## Quick start

Inside Ubuntu on WSL2, after the [one-time setup](docs/local-k8s.md#one-time-setup):

```bash
cd /mnt/c/Khoi/Rider/eShop
dotnet publish src/Services/eShop.Catalog.Api/eShop.Catalog.Api.csproj -c Release \
  -t:PublishContainer -p:ContainerRepository=eshop-catalog-api -p:ContainerImageTag=local \
  -p:ContainerArchiveOutputPath=./eshop-catalog-api-local.tar
sudo k3s ctr images import src/Services/eShop.Catalog.Api/eshop-catalog-api-local.tar
sudo k3s kubectl apply -f deploy/k8s/namespace.yaml
sudo k3s kubectl apply -k deploy/k8s
bash deploy/k8s/port-forward-localhost.sh   # leave open
```

| Open | URL |
|------|-----|
| Swagger | http://localhost:5000/swagger |
| Grafana (admin / admin) | http://localhost:3000 |
| Kafka UI | http://localhost:8080 |
| Kibana | http://localhost:5601 |

Run the tests (no cluster or database needed):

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
