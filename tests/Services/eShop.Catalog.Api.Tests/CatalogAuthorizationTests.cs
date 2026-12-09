using System.Net.Http.Headers;
using System.Text;
using eShop.Catalog.Api.Tests.Support;

namespace eShop.Catalog.Api.Tests;

public sealed class CatalogAuthorizationTests
{
    public static IEnumerable<object[]> Cases
    {
        get
        {
            foreach (var route in new[] { ("GET", "/products"), ("GET", "/products/00000000-0000-0000-0000-000000000001"), ("POST", "/products"), ("PUT", "/products/00000000-0000-0000-0000-000000000001"), ("POST", "/products/import") })
            foreach (var role in new[] { "", "Customer", "CatalogManager", "Administrator" })
                yield return [route.Item1, route.Item2, role];
        }
    }

    [Fact]
    public async Task CatalogEndpointsEnforceRoleMatrix()
    {
        await using var factory = new CatalogApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;
        foreach (var testCase in Cases)
        {
            var method = (string)testCase[0];
            var path = (string)testCase[1];
            var roleValue = (string)testCase[2];
            var role = string.IsNullOrEmpty(roleValue) ? null : roleValue;
            using var request = new HttpRequestMessage(new HttpMethod(method), path)
            {
                Content = method == "GET" ? null : path == "/products/import" ? new MultipartFormDataContent() : new StringContent("{}", Encoding.UTF8, "application/json")
            };
            if (role is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CatalogApiFactory.CreateToken(role));

            using var response = await client.SendAsync(request);
            var isRead = method == "GET";
            var allowed = isRead || role == "Administrator" || role == "CatalogManager" && path != "/products/import";
            if (role is null && !isRead) Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            else if (!allowed) Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{method} {path} for {role} returned {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
            else Assert.DoesNotContain(response.StatusCode, new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden });
        }
    }
}
