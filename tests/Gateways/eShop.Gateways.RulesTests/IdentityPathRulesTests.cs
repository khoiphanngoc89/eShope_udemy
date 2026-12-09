using System.Text.Json;

namespace eShop.Gateways.RulesTests;

public sealed class IdentityPathRulesTests
{
    private const string Issuer = "http://localhost:8088/auth/realms/eshop";
    private const string Metadata = "http://keycloak.identity.svc:8080/auth/realms/eshop/.well-known/openid-configuration";

    [Fact]
    public void Keycloak_RunsUnderTheAuthPathBehindTheProxy()
    {
        var manifest = Read("deploy", "k8s", "keycloak", "base", "keycloak.yaml");

        Assert.Contains("KC_HTTP_RELATIVE_PATH", manifest, StringComparison.Ordinal);
        Assert.Contains("KC_HTTP_MANAGEMENT_RELATIVE_PATH", manifest, StringComparison.Ordinal);
        Assert.Contains("value: http://localhost:8088/auth", manifest, StringComparison.Ordinal);
        Assert.Contains("value: xforwarded", manifest, StringComparison.Ordinal);
        Assert.Contains("proxy_set_header Host $http_host;", Read("deploy", "k8s", "gateway", "locations.conf"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("src/Gateways/eShop.ApiGateway/appsettings.json")]
    [InlineData("src/Services/eShop.Catalog.Api/appsettings.json")]
    [InlineData("deploy/k8s/catalog/catalogapi.yaml")]
    public void Services_UseThePublicIssuerAndInClusterMetadata(string file)
    {
        var text = Read(file.Split('/'));

        Assert.Contains(Issuer, text, StringComparison.Ordinal);
        Assert.Contains(Metadata, text, StringComparison.Ordinal);
        Assert.DoesNotContain("localhost:8180", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Gateway_ExposesOnlyTheAllowListedKeycloakPaths()
    {
        using var settings = JsonDocument.Parse(Read("src", "Gateways", "eShop.ApiGateway", "appsettings.json"));

        var paths = settings.RootElement.GetProperty("ReverseProxy").GetProperty("Routes").EnumerateObject()
            .Where(route => route.Value.GetProperty("ClusterId").GetString() == "keycloak")
            .Select(route => route.Value.GetProperty("Match").GetProperty("Path").GetString())
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
        [
            "/auth/realms/eshop/.well-known/openid-configuration",
            "/auth/realms/eshop/login-actions/{**catch-all}",
            "/auth/realms/eshop/protocol/openid-connect/logout/{**catch-all}",
            "/auth/realms/eshop/protocol/openid-connect/{action:regex(^(auth|token|userinfo|certs)$)}",
            "/auth/resources/{**catch-all}"
        ], paths);
    }

    private static string Read(params string[] parts)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "eShop.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return File.ReadAllText(Path.Combine([directory.FullName, .. parts]));
    }
}
