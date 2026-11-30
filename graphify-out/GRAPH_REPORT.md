# Graph Report - eShop  (2026-12-01)

## Corpus Check
- cluster-only mode — file stats not available

## Summary
- 1215 nodes · 2473 edges · 53 communities (33 shown, 20 thin omitted)
- Extraction: 88% EXTRACTED · 12% INFERRED · 0% AMBIGUOUS · INFERRED: 287 edges (avg confidence: 0.83)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `de1f2ed3`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- Community 0
- Community 1
- Community 2
- Community 3
- Community 4
- Community 5
- Community 6
- Community 7
- Community 8
- Community 9
- Community 10
- Community 11
- Community 12
- Community 13
- Community 14
- Community 15
- Community 16
- Community 17
- Community 18
- Community 19
- Community 20
- Community 21
- Community 22
- Community 23
- Community 24
- Community 25
- Community 26
- Community 27
- Community 28
- Community 29
- Community 30
- Community 31
- Community 32
- Community 33
- Community 34
- Community 35
- Community 36
- Community 37
- Community 38
- Community 39
- Community 40
- Community 41
- Community 42
- Community 43
- Community 44
- Community 45
- Community 46
- Community 47
- Community 48
- Community 49

## God Nodes (most connected - your core abstractions)
1. `InMemorySearchStore` - 60 edges
2. `Product` - 40 edges
3. `InMemoryDocumentSession` - 28 edges
4. `GetProductsQuery` - 26 edges
5. `SearchQuery` - 26 edges
6. `BuildingBlock.Models` - 26 edges
7. `CatalogApiFactory` - 24 edges
8. `eShop.Catalog.Api.Tests` - 23 edges
9. `LocalK8sRulesTests` - 22 edges
10. `BuildingBlock.Search` - 22 edges

## Surprising Connections (you probably didn't know these)
- `CatalogApiFactory` --references--> `InMemorySearchStore`  [EXTRACTED]
  tests/Services/eShop.Catalog.Api.Tests/Support/CatalogApiFactory.cs → src/BuildingBlocks/BuildingBlock/Search/InMemorySearchStore.cs
- `CatalogApiFactory` --references--> `Product`  [EXTRACTED]
  tests/Services/eShop.Catalog.Api.Tests/Support/CatalogApiFactory.cs → src/Services/eShop.Catalog.Api/Models/Product.cs
- `BoomCommand` --implements--> `ICommand`  [EXTRACTED]
  tests/BuildingBlocks/BuildingBlock.Tests/LoggingAndTelemetryBehaviorTests.cs → src/BuildingBlocks/BuildingBlock/Abstractions/Cqrs/ICommand.cs
- `SampleQuery` --implements--> `IQuery`  [EXTRACTED]
  tests/BuildingBlocks/BuildingBlock.Tests/BaseQueryTests.cs → src/BuildingBlocks/BuildingBlock/Abstractions/Cqrs/IQuery.cs
- `RecordingLogger` --references--> `SearchIndexer`  [EXTRACTED]
  tests/BuildingBlocks/BuildingBlock.Tests/SearchStoreTests.cs → src/BuildingBlocks/BuildingBlock/Search/SearchIndexer.cs

## Import Cycles
- None detected.

## Communities (53 total, 20 thin omitted)

### Community 0 - "Community 0"
Cohesion: 0.05
Nodes (10): CatalogApiMetricsTests, CatalogProductSearchIntegrationTests, CreateProductEndpointTests, GetByIdEndpointTests, HybridLogCollectorFailOpenTests, HybridObservabilityFailOpenTests, OpenApiDocumentTests, CatalogApiFactory (+2 more)

### Community 1 - "Community 1"
Cohesion: 0.05
Nodes (22): eShop.Catalog.Api.Products.UpdateProduct, eShop.Catalog.Api.Exceptions, NotFoundException, ServiceUnavailableException, ProductNotFoundException, GetByIdEndpoint, GetByIdResponse, GetByIdHandler (+14 more)

### Community 2 - "Community 2"
Cohesion: 0.06
Nodes (15): eShop.Catalog.Api.Products.ImportProducts, eShop.Catalog.Api.Services, IImportProductsReader, GetProductsValidator, ImportProductEndpoint, ImportProductsResponse, ImportedProduct, ImportProductsCommand (+7 more)

### Community 3 - "Community 3"
Cohesion: 0.05
Nodes (11): LoggingAndTelemetryBehavior, ValidationBehavior, BoomCommand, BoomHandler, CapturingLogger, Entries, LoggingAndTelemetryBehaviorTests, NullScope (+3 more)

### Community 4 - "Community 4"
Cohesion: 0.06
Nodes (25): BuildingBlock.Abstractions, IActivable, IsActive, IAuditable, CreatedAt, CreatedBy, LastModified, LastModifiedBy (+17 more)

### Community 5 - "Community 5"
Cohesion: 0.06
Nodes (44): Confluent.Kafka (2.12.0), Elastic.Clients.Elasticsearch (8.19.13), Elastic.Serilog.Sinks (8.18.2), FluentValidation (12.2.0), FluentValidation.DependencyInjectionExtensions (12.2.0), Mapster (10.0.13), Microsoft.AspNetCore.OpenApi (10.0.1), Microsoft.OpenApi (2.7.5) (+36 more)

### Community 6 - "Community 6"
Cohesion: 0.10
Nodes (4): LoggingConfigurationTests, LoggingEnableTests, LoggingRedactionTests, TraceCorrelationTests

### Community 7 - "Community 7"
Cohesion: 0.10
Nodes (7): eShop.Catalog.Api.Logging, BuildBlock.Logging.Enrichers, BuildBlock.Logging.Extensions, BuildBlock.Logging.Tests, BuildBlock.Logging.Tests.Support, SearchServiceCollectionExtensions, LoggingTestHost

### Community 8 - "Community 8"
Cohesion: 0.11
Nodes (30): check-prerequisites.sh script, check_dir(), check_file(), find_specify_root(), format_speckit_command(), get_current_branch(), get_feature_paths(), get_invoke_separator() (+22 more)

### Community 9 - "Community 9"
Cohesion: 0.08
Nodes (11): CatalogErrorDocument, Exception, Level, Message, ServiceName, SpanId, Timestamp, TraceId (+3 more)

### Community 10 - "Community 10"
Cohesion: 0.07
Nodes (31): additionalProperties, type, type, description, items, type, examples, $id (+23 more)

### Community 11 - "Community 11"
Cohesion: 0.12
Nodes (9): eShop.Catalog.Api.Products.CreateProduct, CreateProductEndpoint, CreateProductRequest, CreateProductResponse, CreateProductCommand, CreateProductHandler, CreateProductResult, CreateProductValidator (+1 more)

### Community 12 - "Community 12"
Cohesion: 0.09
Nodes (7): eShop.Catalog.Api.Options, DependencyInjection, DatabaseOptions, CatalogDb, CatalogStartupTests, DevelopmentLocalSettingsFactory, MissingCatalogDbFactory

### Community 13 - "Community 13"
Cohesion: 0.07
Nodes (5): BuildingBlock.Tests.Support, CarterExtensions, EndpointExceptionExtension, FluentValidationExtensions, MediatRExtensions

### Community 14 - "Community 14"
Cohesion: 0.12
Nodes (6): eShop.Catalog.Api.Products.GetProducts, BuildingBlock.Models, BuildingBlock.Search, BuildingBlock.Exceptions, eShop.Catalog.Api.Search, eShop.Catalog.Api.Products.GetById

### Community 15 - "Community 15"
Cohesion: 0.11
Nodes (6): IRepository, IUnitOfWork, UnitOfWork, ICatalogUnitOfWork, Products, UnitOfWorkTests

### Community 16 - "Community 16"
Cohesion: 0.16
Nodes (6): BuildingBlock.Data, BuildingBlock.Abstractions.Data, eShop.Catalog.Api.Models, eShop.Catalog.Api.Data, eShop.Catalog.Api.Abstractions, RepositoryExtensions

### Community 17 - "Community 17"
Cohesion: 0.11
Nodes (7): ICommand, ICommandHandler, IQuery, IQueryHandler, CommandHandlingTests, PingCommand, PingHandler

### Community 19 - "Community 19"
Cohesion: 0.09
Nodes (21): OrderDirection, Asc, Desc, PaginationRequest, OrderBy, OrderDirection, PageNumber, PageSize (+13 more)

### Community 21 - "Community 21"
Cohesion: 0.12
Nodes (8): NullScope, RecordingLogger, Messages, SampleItem, Name, Price, Tags, SearchIndexerTests

### Community 24 - "Community 24"
Cohesion: 0.21
Nodes (4): eShop.Catalog.Api.Tests, eShop.Catalog.Api.Tests.Support, RepoRoot, Path

### Community 25 - "Community 25"
Cohesion: 0.20
Nodes (3): InMemorySearchStore, Count, Unavailable

### Community 26 - "Community 26"
Cohesion: 0.11
Nodes (7): ElasticsearchOptions, Uri, KafkaOptions, BootstrapServers, GroupId, Topic, SearchIndexerHostedService

### Community 29 - "Community 29"
Cohesion: 0.12
Nodes (4): BuildingBlock.Extensions, eShop.Catalog.Api, OpenTelemetryExtensions, GetByIdRequest

### Community 31 - "Community 31"
Cohesion: 0.14
Nodes (3): IRepositoryQueryBase, RepositoryQueryBase, Session

### Community 32 - "Community 32"
Cohesion: 0.12
Nodes (17): ASPNETCORE_ENVIRONMENT, applicationUrl, commandName, dotnetRunMessages, environmentVariables, launchBrowser, launchUrl, applicationUrl (+9 more)

### Community 33 - "Community 33"
Cohesion: 0.13
Nodes (11): Product, Amount, Categories, CostPrice, Description, FabricCostAccessoriesCost, ImageFile, Name (+3 more)

### Community 34 - "Community 34"
Cohesion: 0.18
Nodes (3): CatalogUnitOfWork, Products, CatalogUnitOfWorkTests

### Community 35 - "Community 35"
Cohesion: 0.14
Nodes (11): SearchQuery, CollectionContainsField, CollectionContainsValue, ContainsField, ContainsValue, ExactMatches, OrderBy, OrderDirection (+3 more)

### Community 36 - "Community 36"
Cohesion: 0.19
Nodes (3): PaginatedResult, GetProductsResponse, GetProductsHandler

### Community 38 - "Community 38"
Cohesion: 0.22
Nodes (5): SearchMetrics, MeterName, SyncLagSeconds, CatalogSearchMetrics, SyncLagSeconds

### Community 40 - "Community 40"
Cohesion: 0.25
Nodes (3): CollectingSink, Events, Instance

### Community 41 - "Community 41"
Cohesion: 0.28
Nodes (3): BuildingBlock.Behaviors, BuildingBlock.Abstractions.Cqrs, BuildingBlock.Tests

## Knowledge Gaps
- **144 isolated node(s):** `Documents`, `Search`, `additionalProperties`, `type`, `type` (+139 more)
  These have ≤1 connection - possible missing edges. (Counts symbols only; 381 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **20 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `CatalogApiFactory` connect `Community 0` to `Community 33`, `Community 37`, `Community 7`, `Community 12`, `Community 22`, `Community 25`?**
  _High betweenness centrality (0.139) - this node is a cross-community bridge._
- **Why does `Product` connect `Community 33` to `Community 0`, `Community 1`, `Community 2`, `Community 34`, `Community 4`, `Community 37`, `Community 39`, `Community 11`, `Community 14`, `Community 15`, `Community 18`, `Community 20`, `Community 22`, `Community 30`?**
  _High betweenness centrality (0.111) - this node is a cross-community bridge._
- **Why does `eShop.Catalog.Api.Tests` connect `Community 24` to `Community 16`, `Community 2`, `Community 14`, `Community 7`?**
  _High betweenness centrality (0.099) - this node is a cross-community bridge._
- **Are the 37 inferred relationships involving `InMemorySearchStore` (e.g. with `.Apply_WhenActiveNotDeleted_UpsertsDocument()` and `.Apply_WhenDeletedOrInactive_RemovesDocument()`) actually correct?**
  _`InMemorySearchStore` has 37 INFERRED edges - model-reasoned connections that need verification._
- **Are the 9 inferred relationships involving `Product` (e.g. with `.Handle()` and `.Handle()`) actually correct?**
  _`Product` has 9 INFERRED edges - model-reasoned connections that need verification._
- **Are the 16 inferred relationships involving `InMemoryDocumentSession` (e.g. with `.Products_HoldsInjectedProductRepository()` and `.SaveChangesAsync_CommitsProductsCreate()`) actually correct?**
  _`InMemoryDocumentSession` has 16 INFERRED edges - model-reasoned connections that need verification._
- **Are the 16 inferred relationships involving `GetProductsQuery` (e.g. with `.AddRoutes()` and `.Handle_WhenSearchIndexIsUnavailable_IncrementsErrors()`) actually correct?**
  _`GetProductsQuery` has 16 INFERRED edges - model-reasoned connections that need verification._