# eShop.Catalog.Api

HTTP API for the product catalog. To run it, see the [repository README](../../../README.md); to deploy and observe it, see [local k3s](../../../docs/local-k8s.md) and [observability](../../../docs/observability.md).

## Architecture

![Catalog.Api components: endpoints, MediatR pipeline, handlers, unit of work, search store, search indexer, data stores and observability](../../../docs/diagrams/catalog-api-components.svg)

Writes go to PostgreSQL through `CatalogUnitOfWork` and `ProductRepository`. Reads come from Elasticsearch, so a saved product appears on browse and get-by-id only after search sync (the dashed arrows) has processed it. Supporting containers such as Kibana, Kafka UI, the exporters and the log collector are not shown. Editable draw.io source (both diagrams, one page each): [docs/diagrams/catalog-api-architecture.drawio](../../../docs/diagrams/catalog-api-architecture.drawio).

## Endpoints

Host port **5000** → container **8080** (`catalogapi:8080` in-stack). HTTP only, no public delete or activate routes. Reads need a signed-in user; writes need a role. The docs page and OpenAPI document are public and on in Development only.

| What | Method | Path | Reads |
|------|--------|------|-------|
| Create product | `POST` | `/products` | catalog store (write) |
| Page / search products | `GET` | `/products` | Elasticsearch `catalog-products` |
| Import products from Excel | `POST` | `/products/import` | catalog store (write) |
| Get product by id | `GET` | `/products/{id}` | Elasticsearch `catalog-products` |
| Update product | `PUT` | `/products/{id}` | catalog store (write) |
| OpenAPI document | `GET` | `/openapi/v1.json` |
| API docs (Swagger UI) | `GET` | `/docs` (through the gateway: `/api/catalog/docs`) |

### Create a product

```http
POST /products
Content-Type: application/json

{
  "name": "Trail Bike",
  "amount": 5,
  "costPrice": 1299.50,
  "sewingCost": 0,
  "fabricCostAccessoriesCost": 0,
  "packagingCost": 0,
  "description": "A sturdy trail bike",
  "imageFile": "trail-bike.png",
  "categories": ["bikes", "outdoor"]
}
```

Required JSON: `name`, `amount`, `costPrice`, `sewingCost`, `fabricCostAccessoriesCost`, `packagingCost`, `description`, `imageFile`, `categories`. Success: `201` and a non-empty `id`. `Location: /products/{id}`.

### Page and search products

`GET /products` query parameters:

| Name | Default | Rules |
|------|---------|-------|
| `pageNumber` | `1` | Must be ≥ 1 |
| `pageSize` | `10` | Must be 1–100 |
| `orderBy` | `CreatedAt` | `CreatedAt`, `LastModified`, `Name`, `CostPrice`, `SewingCost`, `FabricCostAccessoriesCost`, `PackagingCost`, or `Amount` |
| `orderDirection` | `desc` | `asc` or `desc` |
| `name` | omitted | Case-insensitive contains on the **whole name** (not tokenized words). Vietnamese full names work, e.g. `Đầm Alice - size 1 (Xanh dương)`. Accent-folding is not applied: `dam` does not match `Đầm`. |
| `costPrice`, `sewingCost`, `fabricCostAccessoriesCost`, `packagingCost` | omitted | Exact match; reject `< 0` |
| `category` | omitted | Case-insensitive exact match against one listed category |

- Combined search fields are AND. Blank `name` or `category` is ignored.
- Sort ties are ordered by `id` ascending.
- Only active, not-deleted products are returned.
- The response JSON includes `orderBy` and `orderDirection` as **string** enum names (`CreatedAt`, `Desc`, not `0` / `1`). Query parameters use the same names (`?orderBy=Name&orderDirection=Asc`).
- `GET /products` and `GET /products/{id}` read Elasticsearch, not the catalog store. A product that exists only in Postgres is omitted from browse and is **404** on get-by-id until search sync indexes it.
- Index down → `503` `{ message }` (no stack) on browse and get-by-id. Missing index (nothing synced yet) → browse `200` with `items: []`; get-by-id `404`.

```http
GET /products?pageNumber=1&pageSize=10&name=bike&category=outdoor
GET /products?name=Đầm Alice - size 1 (Xanh dương)
```

Success: `200` with `pageNumber`, `pageSize`, `totalCount`, and `items`.

### Import products from Excel

Import products with `POST /products/import` using `multipart/form-data` with a file field named `file`. Upload the `.xlsx` workbook; the importer reads product rows from the `CHI PHÍ` sheet. It maps `Tên sản phẩm`, `Số lượng đặt may`, `Chi phí may/SP`, `Vải + Phụ liệu/SP`, `Đóng gói/SP`, and `Giá vốn/SP` to product fields. A blank cost is treated as zero; if per-product cost is blank, it is calculated from the three component costs. Rows without a product name are skipped. The workbook does not supply description, image, or category values, so those are empty on imported products.

Import (like create) returns after the catalog-store commit. Those products appear on `GET /products` and `GET /products/{id}` only after search sync: start `connect-register` with the search stack, then wait a few seconds. If search sync is not running, import still succeeds; browse stays empty or returns 503 if Elasticsearch is down, and get-by-id is 404 until the document is indexed.

```powershell
curl.exe -X POST http://localhost:5000/products/import -F "file=@products.xlsx"
```

### Search sync

Check that Debezium is registered after search sync is up:

```bash
curl http://localhost:8083/connectors/eshop-catalog-product/status
```

If browse stays empty while Postgres has rows, see [Troubleshooting](../../../docs/local-k8s.md#troubleshooting). Operator UIs and ports are listed under [Service URLs](../../../docs/local-k8s.md#service-urls).

## Configuration

- Wiring: `Program.cs` → `AddCatalogServices()` / `UsePipline()`. Endpoints are Carter modules (for example `CreateProductEndpoint`).
- Persistence is Marten lightweight sessions; the schema is `AutoCreate.CreateOrUpdate` on first write.
- Required setting: `ConnectionStrings:CatalogDb`.
- In-stack connection string (local-development credentials, TLS off):

  ```
  Host=catalogdb;Port=5432;Database=catalog;Username=catalog;Password=catalog;SSL Mode=Disable
  ```

- Compose sends OTLP to `http://lgtm:4318`. Error/Fatal logs also go to Elasticsearch `catalog-app-logs` when `Serilog__Elasticsearch__Nodes__0` is set. Isolated tests do not set that sink.

## Data access

- Each entity has its own repository contract (for Catalog, `IProductRepository`) built on `GenericRepository<T>`.
- A service unit of work derives from `UnitOfWork`, exposes typed repository properties and commits everything with one `SaveChangesAsync`. Repositories come from the request's `IServiceProvider`.
- Repositories and units of work are registered as **scoped**. The request scope disposes them and the Marten session, so handlers do not dispose what they are given.
- Delete is a soft delete. Repository reads return only active, not-deleted records.

To add a repository: declare `IXRepository : IRepository<X>`, implement it from `GenericRepository<X>`, register it with `AddScoped`, and add a property on the service's unit of work that returns `GetRepository<IXRepository>()`.
