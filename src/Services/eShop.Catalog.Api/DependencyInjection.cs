using BuildingBlock.Logging.Extensions;
using BuildingBlock.Core.Exceptions;
using BuildingBlock.Core.Search;
using eShop.Catalog.Api.Data;
using eShop.Catalog.Api.Data.Repositories;
using eShop.Catalog.Api.Logging;
using eShop.Catalog.Api.Search;
using eShop.Catalog.Api.Services;
using Microsoft.Extensions.Options;
using eShop.Catalog.Api.Options;
using JasperFx;
using JasperFx.OpenTelemetry;
using BuildingBlock.Security;
using eShop.Catalog.Api.OpenApi;
using Microsoft.AspNetCore.Authorization;

namespace eShop.Catalog.Api;

public static class DependencyInjection
{
    public static WebApplicationBuilder AddInfrastructure(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (builder.Environment.IsDevelopment())
        {
            builder.Configuration.AddJsonFile(
                "appsettings.Development.local.json",
                optional: true,
                reloadOnChange: true);
        }

        return builder;
    }
    internal static WebApplication AddCatalogServices(this WebApplicationBuilder builder)
    {
        builder.AddCatalogErrorLogSink();
        builder.AddAppLogging();
        builder.Services.AddEShopAuthentication(builder.Configuration, builder.Environment);
        builder.Services.AddAuthorization(options => options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        builder.Services.AddCatalogOpenApi(builder.Configuration);
        builder.Services.AddCatalogApiVersioning();
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
        builder.Services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
        builder.Services.AddFluentValidation();
        builder.Services.AddAppCarter();
        builder.Services.AddAppMediatR();
        builder.Services.AddAppMapster();
        builder.Services.AddScoped<IProductRepository, ProductRepository>();
        builder.Services.AddScoped<ICatalogUnitOfWork, CatalogUnitOfWork>();
        builder.Services.AddScoped<IImportProductsReader, ImportProductsReader>();
        builder.Services.AddOptions<DatabaseOptions>()
            .Bind(builder.Configuration.GetSection(DatabaseOptions.SectionName))
            .Validate(options => !string.IsNullOrWhiteSpace(options.CatalogDb),
                $"{DatabaseOptions.SectionName}:CatalogDb must be configured.")
            .ValidateOnStart();
        builder.Services.AddSingleton(CatalogSearchMetrics.Instance);
        builder.Services.AddSearchIndex<Product>(builder.Configuration, "catalog-products");
        builder.Services.PostConfigure<KafkaOptions>(options =>
        {
            if (string.IsNullOrWhiteSpace(options.GroupId))
            {
                options.GroupId = "eshop.catalog.search";
            }

            if (string.IsNullOrWhiteSpace(options.Topic))
            {
                options.Topic = "eshop.catalog.sync.public.mt_doc_product";
            }
        });

        builder.Services.AddMarten(serviceProvider =>
        {
            var databaseOptions = serviceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value;
            var options = new StoreOptions();
            options.Connection(databaseOptions.CatalogDb);
            options.AutoCreateSchemaObjects = AutoCreate.CreateOrUpdate;
            options.Schema.For<Product>();
            options.OpenTelemetry.TrackConnections = TrackLevel.Normal;
            options.OpenTelemetry.TrackEventCounters();
            return options;
        }).UseLightweightSessions();

        builder.Services.AddAppOpenTelemetry(
            builder.Environment.ApplicationName,
            tracing => tracing.AddSource("Marten"),
            metrics =>
            {
                metrics.AddMeter(CatalogSearchMetrics.MeterName);
                metrics.AddMeter(SearchMetrics.SharedMeterName);
            });
        return builder.Build();
    }

    internal static WebApplication UsePipline(this WebApplication app)
    {
        if (!string.IsNullOrWhiteSpace(app.Configuration[$"{KafkaOptions.SectionName}:BootstrapServers"]))
        {
            app.Services.GetRequiredService<Marten.IDocumentStore>()
                .Storage.ApplyAllConfiguredChangesToDatabaseAsync()
                .GetAwaiter()
                .GetResult();
        }

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi().AllowAnonymous();
            app.UseCatalogDocsRedirect();
            app.MapCatalogDocsAssets();
            app.UseSwaggerUI(options =>
            {
                options.AddCatalogDefinitions();
                options.AddCatalogTheme();
            });
        }

        app.UseExceptionHandler();
        app.UseHttpsRedirection();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapCarter();
        return app;
    }

    internal static WebApplication Logging(this WebApplication app)
    {
        app.Lifetime.ApplicationStarted.Register(() =>
        app.Logger.LogInformation("{ApplicationName} started", app.Environment.ApplicationName));
        app.Lifetime.ApplicationStopping.Register(() =>
            app.Logger.LogInformation("{ApplicationName} is shutting down", app.Environment.ApplicationName));
        return app;
    }
}
