using eShop.ApiGateway.Tests.Support;
using System.Diagnostics;
using System.Net.Http.Headers;

namespace eShop.ApiGateway.Tests;

public sealed class MaskingTests
{
    [Fact]
    public async Task SensitiveHeadersAndQueryValues_DoNotAppearInCapturedActivityOrLogs()
    {
        var activities = new System.Collections.Concurrent.ConcurrentQueue<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity => activities.Enqueue(activity)
        };
        ActivitySource.AddActivityListener(listener);
        await using var factory = new GatewayFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/catalog/products?password=query-secret&token=query-token&ok=yes");
        var token = GatewayFactory.CreateToken(roles: ["Customer"]);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("Cookie", "session=cookie-secret");

        using var response = await client.SendAsync(request);
        var searchable = string.Join("\n", factory.CapturedLogs.Concat(activities.ToArray().SelectMany(activity => activity.TagObjects.Select(tag => $"{tag.Key}={tag.Value}"))));

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.DoesNotContain(token, searchable, StringComparison.Ordinal);
        Assert.DoesNotContain("cookie-secret", searchable, StringComparison.Ordinal);
        Assert.DoesNotContain("query-secret", searchable, StringComparison.Ordinal);
        Assert.DoesNotContain("query-token", searchable, StringComparison.Ordinal);
        Assert.Contains("url.query=password=%2A%2A%2A", searchable, StringComparison.Ordinal);
    }
}
