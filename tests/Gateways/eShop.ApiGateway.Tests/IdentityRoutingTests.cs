using System.Net;
using System.Net.Http.Headers;
using eShop.ApiGateway.Tests.Support;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace eShop.ApiGateway.Tests;

public sealed class IdentityRoutingTests
{
    private const string Realm = "/auth/realms/eshop";
    private const string Issuer = "http://localhost:8088/auth/realms/eshop";

    [Theory]
    [InlineData(Realm + "/.well-known/openid-configuration")]
    [InlineData(Realm + "/protocol/openid-connect/auth")]
    [InlineData(Realm + "/protocol/openid-connect/token")]
    [InlineData(Realm + "/protocol/openid-connect/userinfo")]
    [InlineData(Realm + "/protocol/openid-connect/certs")]
    [InlineData(Realm + "/protocol/openid-connect/logout")]
    [InlineData(Realm + "/protocol/openid-connect/logout/logout-confirm")]
    [InlineData(Realm + "/login-actions/authenticate")]
    [InlineData("/auth/resources/abc/login/keycloak/css/login.css")]
    public async Task AllowedPath_IsProxiedUnchangedWithoutSignIn(string path)
    {
        await using var factory = new GatewayFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(path, await response.Content.ReadAsStringAsync());
        Assert.Equal(1, factory.Calls);
    }

    [Theory]
    [InlineData("/auth")]
    [InlineData("/auth/admin/")]
    [InlineData("/auth/admin/realms/eshop/users")]
    [InlineData("/auth/realms/master/protocol/openid-connect/token")]
    [InlineData("/auth/realms/other/.well-known/openid-configuration")]
    [InlineData(Realm + "/account/")]
    [InlineData(Realm + "/clients-registrations/default")]
    [InlineData(Realm + "/protocol/saml")]
    [InlineData(Realm + "/protocol/openid-connect/revoke")]
    public async Task OtherIdentityPath_ReturnsRouteNotFoundWithoutCallingKeycloak(string path)
    {
        await using var factory = new GatewayFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("route_not_found", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(0, factory.Calls);
    }

    [Theory]
    [InlineData(Issuer, HttpStatusCode.Accepted)]
    [InlineData("http://localhost:8180/realms/eshop", HttpStatusCode.Unauthorized)]
    public async Task TokenIssuer_OnlyThePublicGatewayAddressIsAccepted(string issuer, HttpStatusCode expected)
    {
        await using var factory = new GatewayFactory();
        using var configured = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration(
            (_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Security:Issuer"] = Issuer })));
        using var client = configured.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GatewayFactory.CreateToken(issuer: issuer));

        using var response = await client.GetAsync("/api/catalog/other");

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task KeycloakUnavailable_ReturnsGatewayErrorAndStaysReady()
    {
        await using var factory = new GatewayFactory(downstreamUnavailable: true);
        using var client = factory.CreateClient();

        using var response = await client.PostAsync(Realm + "/protocol/openid-connect/token", new FormUrlEncodedContent([]));
        using var ready = await client.GetAsync("/ready");

        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.BadGateway, HttpStatusCode.ServiceUnavailable });
        Assert.Contains("upstream_unavailable", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
    }
}
