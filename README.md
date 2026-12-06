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
| [BuildBlock.Logging](src/BuildingBlocks/BuildBlock.Logging/) | Shared Serilog and OTLP logging |
| [BuildBlock.Security](src/BuildingBlocks/BuildBlock.Security/) | Keycloak JWT authentication, role policies, user-token forwarding |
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
| Catalog through the gateway | `http://localhost:8088/api/catalog/products` |
| Keycloak | `http://localhost:8180` (realm `eshop`; users `customer1`, `manager1`, `admin1`; roles `Customer`, `CatalogManager`, `Administrator`) |
| nginx | TLS, request size and per-client rate limits, JSON error pages, JSON access log with the trace ID |
| YARP | routing, JWT check and role policies, trace ID header `X-Trace-Id`, masking, reserved-header removal |
| Port-forwards | `bash deploy/k8s/port-forward-localhost.sh` |

Grafana, Kibana and Kafka UI also sign in through Keycloak (Administrator only). Services that call other services forward the user's token with `AddUserTokenForwarding()` from `BuildBlock.Security`.

### Diagrams

**Request path and where each concern lives**

```mermaid
flowchart LR
    client["Client"]
    subgraph gw["namespace gateway"]
        nginx["nginx (edge)<br/>TLS, rate and size limits,<br/>JSON errors, access log"]
        yarp["YARP apigateway<br/>JWT check, role policies,<br/>masking, X-Trace-Id"]
    end
    subgraph cat["namespace catalog"]
        catalog["Catalog API<br/>re-checks JWT and roles"]
        pg[("PostgreSQL")]
    end
    subgraph idp["namespace identity"]
        kc["Keycloak<br/>realm eshop"]
    end
    client -->|"HTTP 8088 / HTTPS 8443"| nginx
    nginx -->|"traceparent"| yarp
    yarp -->|"user token forwarded"| catalog
    catalog --> pg
    yarp -. "signing keys" .-> kc
    catalog -. "signing keys" .-> kc
    client -. "sign in, get token" .-> kc
```

Catalog is a ClusterIP service with a NetworkPolicy that admits only the YARP pods, so nothing reaches it except through the gateway.

**Sign-in and role checks** (the same JWT is checked at both YARP and Catalog)

```mermaid
sequenceDiagram
    autonumber
    actor U as User
    participant KC as Keycloak
    participant N as nginx
    participant G as YARP gateway
    participant C as Catalog API
    U->>KC: sign in (customer1, manager1 or admin1)
    KC-->>U: access token with realm roles
    U->>N: POST /api/catalog/products + Bearer token
    N->>G: forward (size and rate limits passed)
    G->>G: validate token, then policy CatalogWrite
    alt no or invalid token
        G-->>U: 401 JSON error
    else role is Customer
        G-->>U: 403 JSON error
    else CatalogManager or Administrator
        G->>C: forward with the same Authorization header
        C->>C: validate token and policy again
        C-->>U: result (through YARP and nginx)
    end
```

| Operation | Anonymous | Customer | CatalogManager | Administrator |
|-----------|-----------|----------|----------------|---------------|
| `GET /api/catalog/products` and `/{id}` | allowed | allowed | allowed | allowed |
| `POST`, `PUT` products | 401 | 403 | allowed | allowed |
| `POST /api/catalog/products/import` | 401 | 403 | 403 | allowed |

**One trace ID across every hop**

```mermaid
sequenceDiagram
    participant N as nginx
    participant G as YARP gateway
    participant C as Catalog API
    participant L as Grafana LGTM
    N->>N: take or create the W3C trace ID
    N->>G: traceparent header
    G->>C: same traceparent
    C-->>G: response
    G-->>N: response + X-Trace-Id
    N-->>N: write the trace ID in the JSON access log
    G--)L: spans, metrics and logs over OTLP
    C--)L: spans and logs over OTLP
    Note over N,L: One ID finds the request in nginx logs, YARP and Catalog logs, and traces
```

**Tools sign-in (Administrator only)**

```mermaid
flowchart LR
    admin["Administrator<br/>admin1"]
    kc["Keycloak<br/>flow: administrator-only browser"]
    subgraph viewer["namespace viewer"]
        grafana["Grafana"]
    end
    subgraph search["namespace search"]
        kafkaui["Kafka UI"]
        proxy["oauth2-proxy"]
        kibana["Kibana (ClusterIP)"]
    end
    admin -->|"OIDC"| grafana
    admin -->|"OIDC"| kafkaui
    admin -->|"OIDC"| proxy
    proxy -->|"only the proxy may connect"| kibana
    grafana -. "client grafana" .-> kc
    kafkaui -. "client kafka-ui" .-> kc
    proxy -. "client kibana-proxy" .-> kc
    kc -->|"Customer or CatalogManager: access denied"| denied["Sign-in refused"]
```

**Token forwarding between services**

```mermaid
sequenceDiagram
    participant U as User
    participant A as Service A
    participant B as Service B
    U->>A: request + Bearer token
    A->>A: validate token (sub, roles)
    A->>B: AddUserTokenForwarding() copies the Authorization header
    Note over A,B: Only to hosts in Security:ForwardTo (*.svc, *.svc.cluster.local). Never to other hosts, never logged.
    B->>B: validate the same token, apply B's own roles
    B-->>A: response
    A-->>U: response
```

**What runs in the cluster**

```mermaid
flowchart TB
    subgraph k3s["k3s on WSL2"]
        subgraph gateway["gateway"]
            nginx["nginx + exporter"]
            apigw["apigateway (YARP)"]
        end
        subgraph identity["identity"]
            keycloak["Keycloak 26 (dev realm)"]
        end
        subgraph catalog["catalog"]
            catalogapi["catalogapi"]
            catalogdb[("catalogdb")]
        end
        subgraph search["search"]
            es["Elasticsearch"]
            kafka["Kafka + Connect"]
            kibana["Kibana + oauth2-proxy"]
            kafkaui["Kafka UI"]
        end
        subgraph viewer["viewer"]
            lgtm["Grafana LGTM"]
            alloy["Alloy and exporters"]
        end
    end
    pf["port-forward-localhost.sh<br/>8088, 8443, 8180 and tool ports"] --> nginx
    pf --> keycloak
    nginx --> apigw --> catalogapi --> catalogdb
    catalogdb -. "Debezium" .-> kafka --> catalogapi
    catalogapi --> es
    apigw -. "OTLP" .-> lgtm
    alloy -. "logs and metrics" .-> lgtm
```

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
