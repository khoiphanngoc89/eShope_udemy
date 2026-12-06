# Observability (Grafana LGTM)

Grafana, Loki, Tempo and Prometheus in one local container. How to start it: [local k3s](local-k8s.md). Kafka UI (topic payloads) is at http://localhost:8080.

## Overview

One container. Sign-in: **admin** / **admin**. Catalog still starts if LGTM is down.

| What | In-stack | Published port |
|------|----------|----------------|
| Grafana UI | `lgtm:3000` | `3000` |
| OTLP HTTP | `lgtm:4318` | `4318` |
| OTLP gRPC | `lgtm:4317` | `4317` |

Catalog compose sends OTLP to `http://lgtm:4318`. Catalog Error/Fatal logs also go to Elasticsearch `catalog-app-logs` when `Serilog__Elasticsearch__Nodes__0` is set. Isolated `dotnet test` does not set that sink.

### Dashboards

Loki (`3100`), Tempo (`3200`), Prometheus (`9090`) stay inside the container. In Grafana:

- **Ops/Infra** (Prometheus only) — one product-stack overview (Catalog.Api, Kafka, connector, search index, Kibana, Kafka UI, exporters). Healthy = process up. Stopped or missing = not healthy. Overview shows **CPU and RAM** for those identities. **Catalog Db** is its own row (up, connections, size). Zero store size or ES documents is valid and is not not-healthy. A bottom **Grafana / LGTM disk** panel shows Prometheus TSDB size inside `lgtm`. There is no service dropdown. Collector and Grafana are not required on the health overview. Catalog does not scrape the store or cadvisor.
- **Log/App** (Elasticsearch data source, provisioned) — why it broke? Filter `service.name` = `eShop.Catalog.Api`.
- **Explore → Loki** — process-line search. Loki is not replaced. Do not add a Loki data source. Last **15 minutes**. Empty before first write is valid.

Check the exporters from Windows:

```powershell
curl.exe -s http://localhost:9114/metrics | findstr elasticsearch_cluster_health_
curl.exe -s http://localhost:9308/metrics | findstr kafka_brokers
curl.exe -s http://localhost:9187/metrics | findstr pg_up
```

### Loki queries

Grafana: compose `http://127.0.0.1:3000` or k3s NodePort `http://<wsl-ip>:30000` → **Explore → Loki**. Same LogQL on both (k3s Alloy sets `compose_service` from the pod `app` label).

**Catalog application** (OTLP only — not a container copy):

```logql
{service_name=~".*eShop.Catalog.Api.*"}
{service_name=~".*eShop.Catalog.Api.*"} |= "Error"
{service_name=~".*eShop.Catalog.Api.*"} |= "failed"
```

**trace_id / span_id** (on Catalog **request** rows only; startup lines have none). Console text uses `TraceId:` / `SpanId:`. OTLP fields are `trace_id` / `span_id`. Paste an id from a request row or from Tempo.

```logql
{service_name=~".*eShop.Catalog.Api.*"} |= "TraceId:"
{service_name=~".*eShop.Catalog.Api.*"} | line_format "{{__line__}}\ntrace_id='{{.trace_id}}'\nspan_id='{{.span_id}}'"
{service_name=~".*eShop.Catalog.Api.*"} | trace_id!="" | line_format "{{.trace_id}}  {{.span_id}}  {{__line__}}"
{service_name=~".*eShop.Catalog.Api.*"} | trace_id="<paste-trace-id>"
{service_name=~".*eShop.Catalog.Api.*"} | span_id="<paste-span-id>"
{service_name=~".*eShop.Catalog.Api.*"} |= "<paste-trace-id>"
```

**Store / search-sync process lines** (Alloy → Loki). `{compose_service="kafka"}` is broker process text, not topic JSON — payloads stay in Kafka UI.

```logql
{compose_service="catalogdb"}
{compose_service="kafka"}
{compose_service="connect"}
{compose_service="elasticsearch"}
{compose_service="kibana"}
{compose_service="kafka-ui"}
```

**Exporters / cadvisor** (when those pods are up):

```logql
{compose_service="postgres-exporter"}
{compose_service="elasticsearch-exporter"}
{compose_service="kafka-exporter"}
{compose_service="cadvisor"}
```

Useful filters on any of the above:

```logql
{compose_service="catalogdb"} |= "error" or |= "ERROR" or |= "fatal"
{compose_service="elasticsearch"} |= "Exception"
{service_name=~".*eShop.Catalog.Api.*"} | json | level="Error"
```

Do **not** use a Catalog container-tail selector for request logs. Catalog request lines use the `service_name` queries only. Catalog and Kafka stay up if `log-collector`, `cadvisor`, or `postgres-exporter` is stopped.

### Traces (Tempo)

`trace_id` / `span_id` are fields on **request** rows, not in the default message text. Startup lines have none. After a request, copy `trace_id` from Loki and paste it in **Explore → Tempo** (service `eShop.Catalog.Api`) to open the same waterfall.

After Catalog handles at least one public request with LGTM up, open Grafana **Explore → Tempo → Search** and filter service name `eShop.Catalog.Api`. That request’s waterfall must appear. A Tempo service graph is not required. Catalog still starts if Tempo is down.
