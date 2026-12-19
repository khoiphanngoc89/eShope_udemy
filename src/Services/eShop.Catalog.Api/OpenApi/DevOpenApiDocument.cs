using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using System.Reflection;
using Swashbuckle.AspNetCore.SwaggerUI;

namespace eShop.Catalog.Api.OpenApi;

internal static class DevOpenApiDocument
{
    internal const string SchemeName = "keycloak";
    internal const string Title = "eShop Catalog API";

    internal const string DocsPath = "docs";

    private const string Description = """
        Product catalog of the eShop demo.

        **Sign in:** click **Authorize**, keep client id `eshop-dev-cli`, then enter a dev user
        (`customer1`, `manager1` or `admin1`).

        **Who can do what:** any signed-in user can read; `CatalogManager` and `Administrator` can create
        and update; only `Administrator` can import.

        **Version:** pick one under **Select a definition**; it is sent with every call.
        """;

    internal const string DevClientId = "eshop-dev-cli";

    private const string DefaultTokenUrl = "http://localhost:8088/auth/realms/eshop/protocol/openid-connect/token";

    internal static void AddDevDocument(this OpenApiOptions options, IConfiguration configuration, string version)
    {
        var serverUrl = configuration["OpenApi:ServerUrl"] ?? "/";
        var tokenUrl = new Uri(configuration["OpenApi:TokenUrl"] ?? DefaultTokenUrl);

        options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info = new OpenApiInfo { Title = Title, Version = version, Description = Description };
            document.Tags = new HashSet<OpenApiTag>
            {
                new() { Name = "Products", Description = "Browse, create, update and import catalog products." }
            };
            document.Servers = [new OpenApiServer { Url = serverUrl }];

            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            document.Components.SecuritySchemes[SchemeName] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.OAuth2,
                Description = "Sign in as customer1, manager1 or admin1 (dev realm). Client id: " + DevClientId,
                Flows = new OpenApiOAuthFlows
                {
                    Password = new OpenApiOAuthFlow
                    {
                        TokenUrl = tokenUrl,
                        Scopes = new Dictionary<string, string>()
                    }
                }
            };

            document.Security ??= [];
            document.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(SchemeName, document)] = []
            });

            return Task.CompletedTask;
        });
    }

    internal static IServiceCollection AddCatalogOpenApi(this IServiceCollection services, IConfiguration configuration)
    {
        foreach (var version in CatalogApiVersioning.SupportedVersions)
        {
            var current = version;
            services.AddOpenApi(CatalogApiVersioning.DocumentName(current), options =>
            {
                options.ShouldInclude = description => CatalogApiVersioning.Serves(description, current);
                options.AddDevDocument(configuration, current);
            });
        }

        return services;
    }

    internal static void AddCatalogDefinitions(this SwaggerUIOptions options)
    {
        foreach (var version in CatalogApiVersioning.SupportedVersions)
        {
            options.SwaggerEndpoint($"../openapi/{CatalogApiVersioning.DocumentName(version)}.json", $"{Title} v{version}");
        }

        options.OAuthClientId(DevClientId);
        options.UseRequestInterceptor($$"""
            (req) => {
              const m = /openapi\/v(\d+(?:\.\d+)?)\.json/.exec(window.ui.specSelectors.url());
              const skip = req.url.includes('/openapi/') || req.url.includes('/auth/') || req.url.includes('{{CatalogApiVersioning.QueryName}}=');
              if (m && !skip) {
                const version = m[1].includes('.') ? m[1] : m[1] + '.0';
                req.url += (req.url.includes('?') ? '&' : '?') + '{{CatalogApiVersioning.QueryName}}=' + version;
              }
              return req;
            }
            """);
    }

    internal static void AddCatalogTheme(this SwaggerUIOptions options)
    {
        options.RoutePrefix = DocsPath;
        options.DocumentTitle = Title + " - API reference";
        options.DocExpansion(DocExpansion.List);
        options.DefaultModelsExpandDepth(-1);
        options.DisplayRequestDuration();
        options.EnableDeepLinking();
        options.EnablePersistAuthorization();
        options.EnableTryItOutByDefault();
        options.InjectStylesheet("assets/docs.css");
        options.InjectJavascript("assets/docs.js");
    }

    internal static IApplicationBuilder UseCatalogDocsRedirect(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            if (HttpMethods.IsGet(context.Request.Method)
                && context.Request.Path.Value?.TrimEnd('/').Equals("/" + DocsPath, StringComparison.OrdinalIgnoreCase) == true)
            {
                context.Response.Redirect(DocsPath + "/index.html");
                return;
            }

            await next();
        });

    internal static void MapCatalogDocsAssets(this IEndpointRouteBuilder app)
    {
        foreach (var (file, contentType) in new[] { ("docs.css", "text/css"), ("docs.js", "text/javascript") })
        {
            var content = ReadAsset(file);
            app.MapGet($"/{DocsPath}/assets/{file}", () => Results.Text(content, contentType))
                .AllowAnonymous()
                .ExcludeFromDescription();
        }
    }

    private static string ReadAsset(string file)
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream($"{assembly.GetName().Name}.OpenApi.Docs.{file}")
            ?? throw new InvalidOperationException($"Embedded docs asset '{file}' is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
