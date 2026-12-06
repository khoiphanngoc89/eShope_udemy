# Specs

Work is spec-driven. Specs live in `specs/`, which is git-ignored, so they exist only in a working copy that has them.

| Spec | What it added |
|------|----------------|
| 001-serilog-otel-logging | Shared Serilog + OTLP, TraceId/SpanId, fail-open export |
| 002-activate-loki-grafana | LGTM in compose; Loki already selected in Grafana |
| 003-catalog-buildingblocks-tests | Isolated Catalog + building-block tests |
| 004-catalog-postgres-compose | `catalogdb` + `catalogapi` in compose |
| 005-catalog-page-entities | Paginated browse, name/price/category search, shared `BaseEntity` |
| 006-hybrid-observability | Grafana Ops/Infra (Prometheus + exporter) and Log/App (Catalog Error → ES); fail-open Catalog |
| 007-loki-promtail | Alloy collector: Catalog + Kafka broker stdout → existing Loki; topic payloads stay in Kafka UI |
| 008-all-container-logs | All non-app container logs in Loki (no Catalog duplicate); Ops/Infra overview + click for CPU/RAM and store health |
| 009-local-k8s-wsl2 | k3s in Ubuntu WSL2 hosts the full compose-equivalent stack; Catalog URL stays `localhost:5000` via port-forward |
| 010-wsl2-jenkins-cicd | Specification for local Jenkins CI/CD on WSL2 |
| 011-repository-uow-redesign | Per-entity repository contracts, provider-based unit of work, disposal |
