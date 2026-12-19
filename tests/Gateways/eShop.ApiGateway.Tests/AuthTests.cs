using eShop.ApiGateway.Tests.Support;
using System.Net.Http.Headers;
using BuildingBlock.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace eShop.ApiGateway.Tests;

public sealed class AuthTests
{
    [Fact]
    public async Task ProtectedRoute_RequiresValidTokenAndDoesNotCallServiceWithoutIt()
    {
        await using var factory = new GatewayFactory();
        using var client = factory.CreateClient();

        using var missing = await client.PostAsync("/api/catalog/products", new StringContent("{}"));
        var missingBody = await missing.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);
        Assert.Contains("unauthorized", missingBody, StringComparison.Ordinal);
        Assert.Contains("traceId", missingBody, StringComparison.Ordinal);
        Assert.Equal(0, factory.Calls);

        using var authorizedRequest = new HttpRequestMessage(HttpMethod.Post, "/api/catalog/products")
        {
            Content = new StringContent("{}")
        };
        authorizedRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", GatewayFactory.CreateToken(roles: [EShopRoles.CatalogManager]));
        using var authorized = await client.SendAsync(authorizedRequest);
        Assert.True(authorized.StatusCode == HttpStatusCode.Accepted, await authorized.Content.ReadAsStringAsync() + string.Join("\n", factory.CapturedLogs.Where(l => l.Contains("Unhandled"))));
        Assert.Equal(1, factory.Calls);
    }

    [Fact]
    public async Task CatalogReadRoutes_RequireSignInAndUnconfiguredRoutesRequireAuthentication()
    {
        await using var factory = new GatewayFactory();
        using var client = factory.CreateClient();

        using var anonymousRead = await client.GetAsync("/api/catalog/products");
        using var anonymousReadById = await client.GetAsync("/api/catalog/products/42");
        using var protectedRoute = await client.DeleteAsync("/api/catalog/products/42");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousRead.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousReadById.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, protectedRoute.StatusCode);
        Assert.Equal(0, factory.Calls);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GatewayFactory.CreateToken(roles: ["Customer"]));
        using var read = await client.GetAsync("/api/catalog/products");
        using var readById = await client.GetAsync("/api/catalog/products/42");
        Assert.Equal(HttpStatusCode.Accepted, read.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, readById.StatusCode);
        Assert.Equal(2, factory.Calls);
    }

    [Fact]
    public async Task ExpiredAndWrongAudienceTokens_AreRejected()
    {
        await using var factory = new GatewayFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GatewayFactory.CreateToken(expires: DateTime.UtcNow.AddMinutes(-10)));
        using var expired = await client.PostAsync("/api/catalog/products", new StringContent("{}"));
        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GatewayFactory.CreateToken(audience: "wrong"));
        using var wrongAudience = await client.PostAsync("/api/catalog/products", new StringContent("{}"));
        Assert.Equal(HttpStatusCode.Unauthorized, wrongAudience.StatusCode);
        Assert.Equal(0, factory.Calls);
    }

    [Fact]
    public async Task UnreachableMetadataRejectsEveryTokenButSwaggerStaysAvailable()
    {
        await using var factory = new GatewayFactory(metadataAddress: "http://127.0.0.1:1/metadata", useTestSigningKey: false);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GatewayFactory.CreateToken());

        using var protectedResponse = await client.PostAsync("/api/catalog/products", new StringContent("{}"));
        client.DefaultRequestHeaders.Authorization = null;
        using var publicResponse = await client.GetAsync("/api/catalog/openapi/v1.json");

        Assert.True(protectedResponse.StatusCode == HttpStatusCode.Unauthorized, await protectedResponse.Content.ReadAsStringAsync() + string.Join(" | ", factory.CapturedLogs.Where(l => l.Contains("Unhandled"))));
        Assert.Equal(HttpStatusCode.Accepted, publicResponse.StatusCode);
        Assert.Equal(1, factory.Calls);
    }

    [Fact]
    public void TestSigningKey_OutsideDevelopmentFailsAtStartup()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Security:TestSigningKey"] = GatewayFactory.TestSigningKey
        }).Build();
        var services = new ServiceCollection();
        var environment = new TestHostEnvironment { EnvironmentName = Environments.Production };
        var exception = Assert.Throws<InvalidOperationException>(() => services.AddEShopAuthentication(configuration, environment));
        Assert.Contains("TestSigningKey is only supported in Development", exception.ToString(), StringComparison.Ordinal);
    }

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "eShop.ApiGateway";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
