using System.Text.Json;
using eShop.ApiGateway.Tests.Support;
using Microsoft.AspNetCore.Hosting;

namespace eShop.ApiGateway.Tests;

public sealed class RateLimitBackstopTests
{
    [Fact]
    public async Task OverTheBackstop_ReturnsTheRateLimitedJsonErrorWith429()
    {
        await using var factory = new GatewayFactory();
        using var limited = factory.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:PermitLimit", "2"));
        using var client = limited.CreateClient();

        for (var i = 0; i < 2; i++)
        {
            using var ok = await client.GetAsync("/api/catalog/products");
            Assert.NotEqual(HttpStatusCode.TooManyRequests, ok.StatusCode);
        }

        using var response = await client.GetAsync("/api/catalog/products");
        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal("1", response.Headers.RetryAfter?.Delta?.TotalSeconds.ToString());
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("rate_limited", body.RootElement.GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task DefaultBackstop_DoesNotRejectNormalLoad()
    {
        await using var factory = new GatewayFactory();
        using var client = factory.CreateClient();

        for (var i = 0; i < 1500; i++)
        {
            using var response = await client.GetAsync("/api/catalog/products");
            Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
        }
    }
}
