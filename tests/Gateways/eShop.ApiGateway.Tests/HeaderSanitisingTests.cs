using eShop.ApiGateway.Tests.Support;

namespace eShop.ApiGateway.Tests;

public sealed class HeaderSanitisingTests
{
    [Fact]
    public async Task ReservedIdentityHeaders_AreRemovedBeforeForwarding()
    {
        await using var factory = new GatewayFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", GatewayFactory.CreateToken(roles: ["Customer"]));
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/catalog/products");
        request.Headers.TryAddWithoutValidation("X-Forwarded-User", "forged");
        request.Headers.TryAddWithoutValidation("X-User-Role", "Administrator");
        request.Headers.TryAddWithoutValidation("X-User-Id", "attacker");
        request.Headers.TryAddWithoutValidation("X-Internal-Token", "secret");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.DoesNotContain("X-Forwarded-User", factory.LastHeaders.Keys);
        Assert.DoesNotContain("X-User-Role", factory.LastHeaders.Keys);
        Assert.DoesNotContain("X-User-Id", factory.LastHeaders.Keys);
        Assert.DoesNotContain("X-Internal-Token", factory.LastHeaders.Keys);
    }
}
