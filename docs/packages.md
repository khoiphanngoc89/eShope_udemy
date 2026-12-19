# NuGet packages

Packages come from **nuget.org**. There is no `nuget.config` and no private feed. Versions live in each `.csproj` (not central package management), so update this table when a version changes.

Restore from the repo root with `dotnet restore eShop.slnx`. `dotnet build`, `dotnet test` and `dotnet publish` restore automatically if needed.

| Project | Package | Version | Role |
|---------|---------|---------|------|
| `BuildingBlock.Core` | Carter | 10.0.0 | HTTP modules |
| | MediatR | 12.5.0 | Commands / queries |
| | Marten | 9.54.2 | Catalog store (PostgreSQL) |
| | FluentValidation | 12.2.0 | Request validation |
| | FluentValidation.DependencyInjectionExtensions | 12.2.0 | Validator registration |
| | Mapster | 10.0.13 | DTO mapping |
| | Elastic.Clients.Elasticsearch | 8.19.13 | Search index client |
| | Confluent.Kafka | 2.12.0 | Search-sync consumer |
| | OpenTelemetry.Extensions.Hosting | 1.20.1 | Metrics / traces host |
| | OpenTelemetry.Exporter.OpenTelemetryProtocol | 1.20.1 | OTLP export |
| | OpenTelemetry.Instrumentation.AspNetCore | 1.20.1 | ASP.NET metrics |
| | OpenTelemetry.Instrumentation.Http | 1.20.1 | HTTP client metrics |
| `BuildingBlock.Logging` | Serilog.AspNetCore | 9.0.0 | Request logging |
| | Serilog.Enrichers.Environment | 3.0.1 | Environment enricher |
| | Serilog.Sinks.OpenTelemetry | 4.2.0 | Logs → OTLP / Loki |
| `eShop.Catalog.Api` | Marten | 9.54.2 | Product documents |
| | Elastic.Serilog.Sinks | 8.18.2 | Catalog Error/Fatal → ES |
| | Asp.Versioning.Http | 8.1.0 | API versions on endpoints |
| | Microsoft.AspNetCore.OpenApi | 10.0.1 | OpenAPI |
| | Microsoft.OpenApi | 2.7.5 | OpenAPI model |
| | Swashbuckle.AspNetCore.SwaggerUI | 10.3.1 | Swagger UI |
| Tests | xunit | 2.9.3 | Isolated tests |
| | NSubstitute | 5.3.0 | Substitutes (Catalog and building-block tests) |
| | Microsoft.AspNetCore.Mvc.Testing | 10.0.1 | `WebApplicationFactory` |
| | Microsoft.NET.Test.Sdk | 17.14.1 | Test host |
| | xunit.runner.visualstudio | 3.1.4 | Test runner adapter |

Target framework: **net10.0**. Isolated tests do not restore a private Catalog package.
