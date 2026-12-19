using eShop.ApiGateway.Tests.Support;

namespace eShop.ApiGateway.Tests;

public sealed class RoutingTests
{
    [Fact]
    public async Task CatalogPath_IsForwardedAndResponseIsPreserved()
    {
        await using var factory = new GatewayFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", GatewayFactory.CreateToken(roles: ["Customer"]));

        using var response = await client.GetAsync("/api/catalog/products");

        Assert.True(response.StatusCode == HttpStatusCode.Accepted, await response.Content.ReadAsStringAsync());
        Assert.Equal("/products", await response.Content.ReadAsStringAsync());
        Assert.Equal("preserved", response.Headers.GetValues("X-Downstream").Single());
        Assert.Equal(1, factory.Calls);
    }
}
