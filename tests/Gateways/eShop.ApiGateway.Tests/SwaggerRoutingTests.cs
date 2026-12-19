using eShop.ApiGateway.Tests.Support;

namespace eShop.ApiGateway.Tests;

public sealed class SwaggerRoutingTests
{
    [Theory]
    [InlineData("/api/catalog/docs/index.html", "/docs/index.html")]
    [InlineData("/api/catalog/docs/swagger-ui.css", "/docs/swagger-ui.css")]
    [InlineData("/api/catalog/openapi/v1.json", "/openapi/v1.json")]
    public async Task SwaggerPaths_AreProxiedToCatalogWithoutSignIn(string path, string expectedDownstreamPath)
    {
        await using var factory = new GatewayFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(expectedDownstreamPath, await response.Content.ReadAsStringAsync());
        Assert.Equal(1, factory.Calls);
    }

    [Theory]
    [InlineData("/api/catalog/products")]
    [InlineData("/api/catalog/docsx/index.html")]
    [InlineData("/docs/index.html")]
    public async Task OtherCatalogsPaths_AreNotProxiedWithoutSignIn(string path)
    {
        await using var factory = new GatewayFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(path);

        Assert.NotEqual(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(0, factory.Calls);
    }
}
