# eShop

Local .NET 10 e-commerce backend. Today it has one service, **Catalog**: create, import, update, get and search products.

## Built with

<table>
  <tr>
    <td align="center" width="130"><img src="https://cdn.simpleicons.org/dotnet" alt=".NET 10" height="40"><br>.NET 10</td>
    <td align="center" width="130"><img src="https://cdn.simpleicons.org/nginx" alt="nginx" height="40"><br>nginx</td>
    <td align="center" width="130"><img src="https://cdn.simpleicons.org/keycloak" alt="Keycloak" height="40"><br>Keycloak</td>
    <td align="center" width="130"><img src="https://cdn.simpleicons.org/postgresql" alt="PostgreSQL" height="40"><br>PostgreSQL</td>
    <td align="center" width="130"><img src="https://cdn.simpleicons.org/elasticsearch" alt="Elasticsearch" height="40"><br>Elasticsearch</td>
    <td align="center" width="130"><img src="https://cdn.simpleicons.org/apachekafka" alt="Kafka" height="40"><br>Kafka</td>
    <td align="center" width="130"><img src="https://cdn.simpleicons.org/kibana" alt="Kibana" height="40"><br>Kibana</td>
  </tr>
  <tr>
    <td align="center" width="130"><img src="https://cdn.simpleicons.org/grafana" alt="Grafana" height="40"><br>Grafana</td>
    <td align="center" width="130"><img src="https://cdn.simpleicons.org/prometheus" alt="Prometheus" height="40"><br>Prometheus</td>
    <td align="center" width="130"><img src="https://cdn.simpleicons.org/opentelemetry" alt="OpenTelemetry" height="40"><br>OpenTelemetry</td>
    <td align="center" width="130"><img src="https://cdn.simpleicons.org/k3s" alt="k3s" height="40"><br>k3s</td>
    <td align="center" width="130"><img src="https://cdn.simpleicons.org/kubernetes" alt="Kubernetes" height="40"><br>Kubernetes</td>
    <td align="center" width="130"><img src="https://cdn.simpleicons.org/k6" alt="k6" height="40"><br>k6</td>
    <td align="center" width="130"><img src="https://cdn.simpleicons.org/ubuntu" alt="Ubuntu on WSL2" height="40"><br>Ubuntu on WSL2</td>
  </tr>
</table>

Also used, without a logo here: YARP (the .NET reverse proxy), Marten, Carter, MediatR, Debezium, Serilog, Loki and Tempo (in Grafana LGTM), Alloy, and oauth2-proxy.

## Architecture

![eShop architecture: client, nginx, YARP gateway, Keycloak, Catalog API with write, read and search indexer, PostgreSQL, Elasticsearch, Kafka and observability](docs/diagrams/architecture-overview.svg)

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
| [BuildingBlock.Logging](src/BuildingBlocks/BuildingBlock.Logging/) | Shared Serilog and OTLP logging |
| [BuildingBlock.Security](src/BuildingBlocks/BuildingBlock.Security/) | Keycloak JWT authentication, role policies, user-token forwarding |
| [eShop.Catalog.Api](src/Services/eShop.Catalog.Api/) | Catalog HTTP API |
| [eShop.ApiGateway](src/Gateways/eShop.ApiGateway/) | YARP gateway behind nginx |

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

Both do the same thing: the PowerShell script runs the Bash script inside WSL2. It starts k3s, builds the Catalog and API gateway images and imports them, creates the nginx TLS certificate and the tools sign-in secrets (by calling `scripts/gen-dev-cert.sh` and `scripts/gen-tools-secrets.sh`), deploys every service including the gateway and Keycloak, restarts Catalog and the gateway, waits for the rollouts and forwards the ports to localhost. It needs `openssl` and `python3` in Ubuntu. It may ask for your Ubuntu `sudo` password. Run it again after you change code or YAML.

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

## API gateway

Every client request goes **client → nginx (edge) → YARP (.NET gateway) → service**. Catalog is the first service behind it and is no longer reachable from outside the cluster.

| What | Where |
|------|-------|
| Gateway (HTTP / TLS) | `http://localhost:8088`, `https://localhost:8443` (self-signed dev certificate from `scripts/gen-dev-cert.sh`) |
| Catalog API docs through the gateway | `http://localhost:8088/api/catalog/docs` |
| Keycloak | `http://localhost:8088/auth`, through the gateway (realm `eshop`; users `customer1`, `manager1`, `admin1`; roles `Customer`, `CatalogManager`, `Administrator`) |
| nginx | TLS, request size and per-client rate limits, JSON error pages, JSON access log with the trace ID |
| YARP | routing, JWT check and role policies, trace ID header `X-Trace-Id`, masking, reserved-header removal |
| Port-forwards | `bash deploy/k8s/port-forward-localhost.sh` |

Sign-in follows the same path: client → nginx → YARP → Keycloak. Only the sign-in endpoints are routed; the admin console and `master` realm are not. For development administration (including `gateway-rbac-check.sh --promote`) run `ADMIN_PORT_FORWARD=true bash deploy/k8s/port-forward-localhost.sh`, which opens `http://localhost:8180/auth` on this machine only. Sign-in through the HTTPS port 8443 is not supported.

Grafana, Kibana and Kafka UI also sign in through Keycloak (Administrator only). Services that call other services forward the user's token with `AddUserTokenForwarding()` from `BuildingBlock.Security`.

### Diagrams

The picture in [Architecture](#architecture) shows the whole request path. Editable source for all of them: [gateway-diagrams.drawio](docs/diagrams/gateway-diagrams.drawio) (open in draw.io, one tab per diagram).

**Sign-in and role checks** (the same token is checked at YARP and again in Catalog)

![Sign-in and role checks: user signs in through nginx and YARP to Keycloak, then calls Catalog with the token, with the 401, 403 and forwarded outcomes](docs/diagrams/auth-roles-sequence.svg)

| Operation | Anonymous | Customer | CatalogManager | Administrator |
|-----------|-----------|----------|----------------|---------------|
| `GET /api/catalog/products` and `/{id}` | 401 | allowed | allowed | allowed |
| `POST`, `PUT` products | 401 | 403 | allowed | allowed |
| `POST /api/catalog/products/import` | 401 | 403 | 403 | allowed |

Catalog is a ClusterIP service with a NetworkPolicy that admits only the YARP pods, so nothing reaches it except through the gateway.

**One trace ID across every hop**

![One trace ID from nginx through YARP to Catalog, with logs and traces sent to Grafana](docs/diagrams/trace-id-flow.svg)

**Tools sign-in (Administrator only)**

![Grafana, Kafka UI and Kibana behind oauth2-proxy all sign in through Keycloak; only Administrator is admitted](docs/diagrams/tools-sso.svg)

**Token forwarding between services**

![The user's token is forwarded from service A to service B by AddUserTokenForwarding with host allow-list rules](docs/diagrams/token-forwarding.svg)

**What runs in the cluster**

![Namespaces gateway, catalog, identity, search and viewer and the components in each](docs/diagrams/cluster-layout.svg)

**Add a route for a new service (configuration only):**

1. Deploy the service in its own namespace with a ClusterIP Service and a NetworkPolicy that admits only pods labelled `app=apigateway` from namespace `gateway`.
2. Add a route and a cluster to `ReverseProxy` in [appsettings.json](src/Gateways/eShop.ApiGateway/appsettings.json): path `/api/<name>/{**catch-all}`, a `PathRemovePrefix` transform, the Service address as the destination, and an `AuthorizationPolicy` (`default` requires sign-in; use `public` for open routes; `anonymous` is reserved by YARP and fails at startup).
3. Rebuild and import the gateway image, then restart it (commands below). For a quick trial the same settings work as `ReverseProxy__Routes__<name>__...` environment variables on the `apigateway` Deployment, with no rebuild.

```bash
dotnet publish src/Gateways/eShop.ApiGateway/eShop.ApiGateway.csproj -c Release -t:PublishContainer   -p:ContainerRepository=eshop-api-gateway -p:ContainerImageTag=local   -p:ContainerArchiveOutputPath=./eshop-api-gateway-local.tar
wsl -u root -e bash -lc 'cd /mnt/c/Khoi/Rider/eShop &&
  k3s ctr images import src/Gateways/eShop.ApiGateway/eshop-api-gateway-local.tar &&
  k3s kubectl apply -k deploy/k8s/gateway && k3s kubectl -n gateway rollout restart deploy/apigateway'
```

Checks: `scripts/gateway-trace-check.sh` (one trace ID across hops), `scripts/gateway-rbac-check.sh` (role matrix), `scripts/tools-sso-check.sh` (tool sign-in), `scripts/gateway-load.sh` (load and rate-limit fairness), `scripts/gateway-rollout-check.sh` (no drops during a rollout). More: [docs/local-k8s.md](docs/local-k8s.md#api-gateway-nginx--yarp--catalog).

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
| Gateway, Keycloak, tool sign-in | [API gateway](#api-gateway) and [docs/local-k8s.md](docs/local-k8s.md) |
| Logs, metrics, traces | [docs/observability.md](docs/observability.md) |
| NuGet packages and versions | [docs/packages.md](docs/packages.md) |
| Feature specs | [docs/specs.md](docs/specs.md) |

## Project layout

```
eShop.slnx
src/
  BuildingBlocks/
    BuildingBlock.Core/     CQRS, Carter, repository / unit of work, search
    BuildingBlock.Logging/     Serilog + OTLP; AddAppLogging()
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
