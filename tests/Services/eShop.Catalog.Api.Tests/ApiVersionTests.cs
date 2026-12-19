namespace eShop.Catalog.Api.Tests;

public class ApiVersionTests
{
    [Theory]
    [InlineData("/products")]
    [InlineData("/products?api-version=1.0")]
    public async Task SupportedOrMissingVersion_IsAccepted(string url)
    {
        await using var factory = new CatalogApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(url);

        Assert.NotEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task VersionInHeader_IsAccepted()
    {
        await using var factory = new CatalogApiFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/products");
        request.Headers.Add("X-Api-Version", "1.0");

        using var response = await client.SendAsync(request);

        Assert.NotEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("GET", "/products?api-version=2.0")]
    [InlineData("GET", "/products/3f1c7d5e-6a42-4d57-9d3e-1d6f2f0e8b11?api-version=2.0")]
    [InlineData("POST", "/products?api-version=2.0")]
    [InlineData("PUT", "/products/3f1c7d5e-6a42-4d57-9d3e-1d6f2f0e8b11?api-version=2.0")]
    [InlineData("POST", "/products/import?api-version=2.0")]
    public async Task UnknownVersion_IsRejectedOnEveryEndpoint(string method, string url)
    {
        await using var factory = new CatalogApiFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), url);

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
