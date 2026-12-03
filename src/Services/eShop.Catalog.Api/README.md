# eShop.Catalog.Api

HTTP API for the product catalog. Endpoints, local run and deployment steps are in the [repository README](../../../README.md#catalogapi-catalogapi).

## Architecture

```mermaid
flowchart LR
    client([Client])

    subgraph api["eShop.Catalog.Api"]
        write["Write endpoints<br/>POST /products<br/>PUT /products/{id}<br/>POST /products/import"]
        read["Read endpoints<br/>GET /products<br/>GET /products/{id}"]
        mediatr["MediatR pipeline<br/>logging + validation"]
        writeHandlers["Create, Update,<br/>Import handlers"]
        readHandlers["GetProducts,<br/>GetById handlers"]
        uow["CatalogUnitOfWork<br/>+ ProductRepository"]
        search["Product search store<br/>(ISearchStore)"]
        indexer["Background worker<br/>SearchIndexerHostedService<br/>+ SearchIndexer"]
        telemetry["Serilog + OpenTelemetry"]
    end

    postgres[("PostgreSQL<br/>mt_doc_product")]
    debezium["Debezium<br/>(Kafka Connect)"]
    kafka["Kafka<br/>product changes"]
    products[("Elasticsearch<br/>catalog-products")]
    errors[("Elasticsearch<br/>catalog-app-logs")]
    lgtm["Grafana LGTM"]

    client --> write --> mediatr
    client --> read --> mediatr
    mediatr --> writeHandlers --> uow --> postgres
    mediatr --> readHandlers --> search --> products

    postgres -. CDC .-> debezium -.-> kafka -. consume .-> indexer
    indexer -. upsert / delete .-> search

    telemetry -- OTLP --> lgtm
    telemetry -- Error / Fatal --> errors
```

Writes go to PostgreSQL through `CatalogUnitOfWork` and `ProductRepository`. Reads come from Elasticsearch, so a saved product appears on browse and get-by-id only after search sync (dashed lines) has processed it. Supporting containers such as Kibana, Kafka UI, the exporters and the log collector are not shown. Editable draw.io source: [docs/diagrams/catalog-api-architecture.drawio](../../../docs/diagrams/catalog-api-architecture.drawio).
