using Asp.Versioning;
using Asp.Versioning.Builder;
using Microsoft.AspNetCore.Mvc.ApiExplorer;

namespace eShop.Catalog.Api.OpenApi;

internal static class CatalogApiVersioning
{
    internal const string DefaultVersion = "1.0";

    internal static readonly string[] SupportedVersions = [DefaultVersion];

    internal const string QueryName = "api-version";
    internal const string HeaderName = "X-Api-Version";

    internal static IServiceCollection AddCatalogApiVersioning(this IServiceCollection services)
    {
        services.AddApiVersioning(options =>
        {
            options.DefaultApiVersion = ApiVersionParser.Default.Parse(DefaultVersion);
            options.AssumeDefaultVersionWhenUnspecified = true;
            options.ReportApiVersions = true;
            options.ApiVersionReader = ApiVersionReader.Combine(
                new QueryStringApiVersionReader(QueryName),
                new HeaderApiVersionReader(HeaderName));
        });
        return services;
    }

    internal static RouteHandlerBuilder WithVersion(this RouteHandlerBuilder builder, params string[] versions)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var parsed = (versions.Length == 0 ? [DefaultVersion] : versions).Select(version => ApiVersionParser.Default.Parse(version)).ToArray();

        var set = new ApiVersionSetBuilder(name: null);
        foreach (var version in parsed)
        {
            set.HasApiVersion(version);
        }

        builder.WithApiVersionSet(set.Build());
        foreach (var version in parsed)
        {
            builder.MapToApiVersion(version);
        }

        return builder;
    }

    internal static string DocumentName(string version)
    {
        var parsed = ApiVersionParser.Default.Parse(version);
        return parsed.MinorVersion is 0 or null ? $"v{parsed.MajorVersion}" : $"v{parsed.MajorVersion}.{parsed.MinorVersion}";
    }

    internal static bool Serves(ApiDescription description, string version)
    {
        var wanted = ApiVersionParser.Default.Parse(version);
        return description.ActionDescriptor.EndpointMetadata.OfType<ApiVersionMetadata>().FirstOrDefault() is { } metadata
            && metadata.Map(ApiVersionMapping.Explicit | ApiVersionMapping.Implicit).DeclaredApiVersions.Contains(wanted);
    }
}
