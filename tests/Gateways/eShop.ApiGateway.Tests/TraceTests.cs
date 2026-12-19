using eShop.ApiGateway.Tests.Support;

namespace eShop.ApiGateway.Tests;

public sealed class TraceTests
{
    [Fact]
    public async Task MissingTraceParent_CreatesTraceAndForwardsIt()
    {
        await using var factory = new GatewayFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", GatewayFactory.CreateToken(roles: ["Customer"]));

        using var response = await client.GetAsync("/api/catalog/products");

        var forwarded = ParseTraceParent(factory.LastTraceParent);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(forwarded.TraceId, response.Headers.GetValues("X-Trace-Id").Single());
    }

    [Fact]
    public async Task SuppliedTraceParent_PreservesTraceAndCreatesNewSpanPerHop()
    {
        const string traceId = "4bf92f3577b34da6a3ce929d0e0e4736";
        const string spanId = "00f067aa0ba902b7";
        await using var factory = new GatewayFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", GatewayFactory.CreateToken(roles: ["Customer"]));
        client.DefaultRequestHeaders.TryAddWithoutValidation("traceparent", $"00-{traceId}-{spanId}-01");

        using var response = await client.GetAsync("/api/catalog/products");

        var forwarded = ParseTraceParent(factory.LastTraceParent);
        Assert.Equal(traceId, forwarded.TraceId);
        Assert.NotEqual(spanId, forwarded.SpanId);
        Assert.Equal(traceId, response.Headers.GetValues("X-Trace-Id").Single());
    }

    [Fact]
    public async Task MalformedTraceParent_StartsNewTraceAndForwardsDownstreamStatus()
    {
        await using var factory = new GatewayFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", GatewayFactory.CreateToken(roles: ["Customer"]));
        client.DefaultRequestHeaders.TryAddWithoutValidation("traceparent", "not-a-traceparent");

        using var response = await client.GetAsync("/api/catalog/products");

        var forwarded = ParseTraceParent(factory.LastTraceParent);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(forwarded.TraceId, response.Headers.GetValues("X-Trace-Id").Single());
    }

    private static (string TraceId, string SpanId) ParseTraceParent(string? traceParent)
    {
        Assert.NotNull(traceParent);
        var parts = traceParent!.Split('-');
        Assert.Equal(4, parts.Length);
        return (parts[1], parts[2]);
    }
}
