using eShop.ApiGateway.Tests.Support;
using Microsoft.AspNetCore.Http;

namespace eShop.ApiGateway.Tests;

public sealed class ErrorTests
{
    [Fact]
    public async Task DownstreamUnavailable_ReturnsUpstreamUnavailable()
    {
        await using var factory = new GatewayFactory(downstreamUnavailable: true);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", GatewayFactory.CreateToken(roles: ["Customer"]));

        using var response = await client.GetAsync("/api/catalog/products");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Contains("upstream_unavailable", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(1, factory.Calls);
    }

    [Fact]
    public async Task UnknownPath_ReturnsRouteNotFoundWithoutCallingService()
    {
        await using var factory = new GatewayFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/unmatched");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("route_not_found", body, StringComparison.Ordinal);
        Assert.Equal(0, factory.Calls);
    }

    [Fact]
    public async Task DownstreamErrorStatus_IsPassedThrough()
    {
        await using var factory = new GatewayFactory(context =>
        {
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            return context.Response.WriteAsync("service-error");
        });
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", GatewayFactory.CreateToken(roles: ["Customer"]));

        using var response = await client.GetAsync("/api/catalog/products");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("service-error", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SlowDownstream_ReturnsGatewayTimeout()
    {
        await using var factory = new GatewayFactory(async _ => await Task.Delay(TimeSpan.FromSeconds(5)));
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", GatewayFactory.CreateToken(roles: ["Customer"]));

        using var response = await client.GetAsync("/api/catalog/products");

        Assert.Equal(HttpStatusCode.GatewayTimeout, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(body.Contains("upstream_timeout", StringComparison.Ordinal), body);
    }
}
