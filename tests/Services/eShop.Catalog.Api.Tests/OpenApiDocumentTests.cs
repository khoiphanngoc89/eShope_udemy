namespace eShop.Catalog.Api.Tests;

public class OpenApiDocumentTests
{
    [Fact]
    public async Task GetOpenApiDocument_IncludesUpdateProductPutOperation()
    {
        await using var factory = new CatalogApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/openapi/v1.json");
        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var updateProductPath = document.RootElement
            .GetProperty("paths")
            .GetProperty("/products/{id}");

        Assert.True(updateProductPath.TryGetProperty("put", out _));

        var getProductsPath = document.RootElement
            .GetProperty("paths")
            .GetProperty("/products");
        Assert.True(getProductsPath.TryGetProperty("get", out _));
    }

    [Fact]
    public async Task DocsPage_IsPublicAndBareDocsRedirectsRelatively()
    {
        await using var factory = new CatalogApiFactory();
        using var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = null;

        using var bare = await client.GetAsync("/docs");
        using var page = await client.GetAsync("/docs/index.html");

        Assert.Equal(System.Net.HttpStatusCode.Redirect, bare.StatusCode);
        Assert.Equal("docs/index.html", bare.Headers.Location?.OriginalString);
        Assert.Equal(System.Net.HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("swagger-ui", await page.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("/docs/assets/docs.css", "text/css")]
    [InlineData("/docs/assets/docs.js", "text/javascript")]
    public async Task DocsAssets_ArePublicAndServed(string url, string contentType)
    {
        await using var factory = new CatalogApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;

        using var response = await client.GetAsync(url);

        response.EnsureSuccessStatusCode();
        Assert.Equal(contentType, response.Content.Headers.ContentType?.MediaType);
        Assert.False(string.IsNullOrWhiteSpace(await response.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task GetOpenApiDocument_IsPublicAndOffersPasswordSignInAndAuthResponses()
    {
        await using var factory = new CatalogApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/openapi/v1.json");
        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;

        var info = root.GetProperty("info");
        Assert.Equal("eShop Catalog API", info.GetProperty("title").GetString());
        Assert.Equal("1.0", info.GetProperty("version").GetString());

        var scheme = root.GetProperty("components").GetProperty("securitySchemes").GetProperty("keycloak");
        Assert.Equal("oauth2", scheme.GetProperty("type").GetString());
        Assert.EndsWith("/protocol/openid-connect/token",
            scheme.GetProperty("flows").GetProperty("password").GetProperty("tokenUrl").GetString(), StringComparison.Ordinal);
        Assert.Equal(JsonValueKind.Array, root.GetProperty("security").ValueKind);

        foreach (var parameter in root.GetProperty("paths").GetProperty("/products").GetProperty("get").GetProperty("parameters").EnumerateArray())
            Assert.NotEqual("api-version", parameter.GetProperty("name").GetString());

        var responses = root.GetProperty("paths").GetProperty("/products").GetProperty("post").GetProperty("responses");
        Assert.True(responses.TryGetProperty("401", out _));
        Assert.True(responses.TryGetProperty("403", out _));
    }

    [Fact]
    public async Task GetOpenApiDocument_GetProductsEnumsAreJsonStrings()
    {
        await using var factory = new CatalogApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/openapi/v1.json");
        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var parameters = document.RootElement
            .GetProperty("paths")
            .GetProperty("/products")
            .GetProperty("get")
            .GetProperty("parameters");

        var orderBy = Schema(document.RootElement, Parameter(parameters, "orderBy").GetProperty("schema"));
        var orderDirection = Schema(document.RootElement, Parameter(parameters, "orderDirection").GetProperty("schema"));

        AssertJsonStringEnum(orderBy, "CreatedAt", "Name");
        AssertJsonStringEnum(orderDirection, "Desc");
    }

    private static JsonElement Parameter(JsonElement parameters, string name)
    {
        foreach (var parameter in parameters.EnumerateArray())
        {
            if (string.Equals(parameter.GetProperty("name").GetString(), name, StringComparison.OrdinalIgnoreCase))
            {
                return parameter;
            }
        }

        throw new InvalidOperationException($"OpenAPI parameter '{name}' was not found.");
    }

    private static JsonElement Schema(JsonElement document, JsonElement schema)
    {
        if (!schema.TryGetProperty("$ref", out var reference))
        {
            return schema;
        }

        var path = reference.GetString() ?? string.Empty;
        const string prefix = "#/components/schemas/";
        Assert.StartsWith(prefix, path, StringComparison.Ordinal);
        return document.GetProperty("components").GetProperty("schemas").GetProperty(path[prefix.Length..]);
    }

    private static void AssertJsonStringEnum(JsonElement schema, params string[] expected)
    {
        if (schema.TryGetProperty("type", out var type))
        {
            Assert.Equal("string", type.GetString());
        }

        var values = schema.GetProperty("enum").EnumerateArray()
            .Select(item =>
            {
                Assert.Equal(JsonValueKind.String, item.ValueKind);
                return item.GetString()!;
            })
            .ToArray();
        foreach (var name in expected)
        {
            Assert.Contains(values, value => string.Equals(value, name, StringComparison.OrdinalIgnoreCase));
        }
    }
}
