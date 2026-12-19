using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using eShop.ApiGateway.Tests.Support;

namespace eShop.ApiGateway.Tests;

public sealed class RbacTests
{
    public static IEnumerable<object[]> Cases
    {
        get
        {
            foreach (var route in new[] { ("GET", "/api/catalog/products"), ("GET", "/api/catalog/products/42"), ("POST", "/api/catalog/products"), ("PUT", "/api/catalog/products/42"), ("POST", "/api/catalog/products/import") })
            foreach (var role in new[] { "", "Customer", "CatalogManager", "Administrator" })
                yield return [route.Item1, route.Item2, role];
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task CatalogRoutesEnforceRoleMatrix(string method, string path, string roleValue)
    {
        var role = string.IsNullOrEmpty(roleValue) ? null : roleValue;
        await using var factory = new GatewayFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), path) { Content = method == "GET" ? null : new StringContent("{}", Encoding.UTF8, "application/json") };
        if (role is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", GatewayFactory.CreateToken(roles: [role]));

        using var response = await client.SendAsync(request);
        var isRead = method == "GET";
        var allowed = isRead || role == "Administrator" || role == "CatalogManager" && path != "/api/catalog/products/import";
        var authorizedStatus = allowed ? HttpStatusCode.Accepted : HttpStatusCode.Forbidden;
        var expected = role is null ? HttpStatusCode.Unauthorized : authorizedStatus;
        Assert.Equal(expected, response.StatusCode);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.Contains(response.StatusCode == HttpStatusCode.Unauthorized ? "unauthorized" : "forbidden", body, StringComparison.Ordinal);
            using var document = JsonDocument.Parse(body);
            Assert.True(document.RootElement.GetProperty("error").TryGetProperty("traceId", out _));
            Assert.Equal(0, factory.Calls);
        }
        else Assert.Equal(1, factory.Calls);
    }
}
