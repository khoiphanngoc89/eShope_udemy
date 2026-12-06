using System.Text.Json;
using Xunit;

namespace eShop.Gateways.RulesTests;

public class KeycloakRulesTests
{
    private static readonly string[] ExpectedRoles = ["Customer", "CatalogManager", "Administrator"];

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "eShop.sln")) ||
                Directory.Exists(Path.Combine(dir.FullName, "deploy", "keycloak")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate repository root.");
    }

    [Fact]
    public void BaseRealm_DefinesRolesClientLifespan_AndNoUsersOrPasswords()
    {
        var root = FindRepoRoot();
        var path = Path.Combine(root, "deploy", "keycloak", "eshop-realm.json");
        var json = File.ReadAllText(path);

        Assert.DoesNotContain("\"password\"", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"credentials\"", json, StringComparison.OrdinalIgnoreCase);

        using var doc = JsonDocument.Parse(json);
        var rootEl = doc.RootElement;

        Assert.Equal("eshop", rootEl.GetProperty("realm").GetString());
        Assert.True(rootEl.GetProperty("accessTokenLifespan").GetInt32() <= 900);
        Assert.False(rootEl.TryGetProperty("users", out _));

        var roles = rootEl.GetProperty("roles").GetProperty("realm")
            .EnumerateArray()
            .Select(r => r.GetProperty("name").GetString())
            .ToHashSet();

        foreach (var expected in ExpectedRoles)
        {
            Assert.Contains(expected, roles);
        }

        var clients = rootEl.GetProperty("clients").EnumerateArray().ToList();
        Assert.Contains(clients, c => c.GetProperty("clientId").GetString() == "eshop-api");
        Assert.DoesNotContain(clients, c =>
            c.TryGetProperty("directAccessGrantsEnabled", out var d) && d.GetBoolean());
    }

    [Fact]
    public void DevRealm_IsSupersetWithOneSampleUserPerRole()
    {
        var root = FindRepoRoot();
        var path = Path.Combine(root, "deploy", "keycloak", "eshop-realm.dev.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var rootEl = doc.RootElement;

        Assert.Equal("eshop", rootEl.GetProperty("realm").GetString());

        var roles = rootEl.GetProperty("roles").GetProperty("realm")
            .EnumerateArray()
            .Select(r => r.GetProperty("name").GetString())
            .ToHashSet();

        foreach (var expected in ExpectedRoles)
        {
            Assert.Contains(expected, roles);
        }

        var users = rootEl.GetProperty("users").EnumerateArray().ToList();
        Assert.Equal(ExpectedRoles.Length, users.Count);

        foreach (var expected in ExpectedRoles)
        {
            var matching = users.Count(u =>
                u.GetProperty("realmRoles").EnumerateArray().Any(r => r.GetString() == expected));
            Assert.Equal(1, matching);
        }
    }

    [Fact]
    public void Kustomize_BaseDoesNotReferenceDevRealm_OnlyDevOverlayDoes()
    {
        var root = FindRepoRoot();
        var baseKustomization = File.ReadAllText(Path.Combine(root, "deploy", "k8s", "keycloak", "base", "kustomization.yaml"));
        var devKustomization = File.ReadAllText(Path.Combine(root, "deploy", "k8s", "keycloak", "dev", "kustomization.yaml"));

        Assert.DoesNotContain("eshop-realm.dev.json", baseKustomization, StringComparison.Ordinal);
        Assert.Contains("eshop-realm.dev.json", devKustomization, StringComparison.Ordinal);
    }

    [Fact]
    public void K8s_ServiceIsClusterIp_AndNetworkPolicyAllowsOnlyGatewayAndCatalog()
    {
        var root = FindRepoRoot();
        var serviceYaml = File.ReadAllText(Path.Combine(root, "deploy", "k8s", "keycloak", "base", "service.yaml"));
        var netpolYaml = File.ReadAllText(Path.Combine(root, "deploy", "k8s", "keycloak", "base", "networkpolicies.yaml"));

        Assert.Contains("type: ClusterIP", serviceYaml, StringComparison.Ordinal);
        Assert.Contains("default-deny-ingress", netpolYaml, StringComparison.Ordinal);
        Assert.Contains("kubernetes.io/metadata.name: gateway", netpolYaml, StringComparison.Ordinal);
        Assert.Contains("kubernetes.io/metadata.name: catalog", netpolYaml, StringComparison.Ordinal);
    }

    [Fact]
    public void KustomizeRealmCopies_AreByteIdenticalToSources()
    {
        var root = FindRepoRoot();

        var baseSrc = File.ReadAllBytes(Path.Combine(root, "deploy", "keycloak", "eshop-realm.json"));
        var baseCopy = File.ReadAllBytes(Path.Combine(root, "deploy", "k8s", "keycloak", "base", "eshop-realm.json"));
        Assert.Equal(baseSrc, baseCopy);

        var devSrc = File.ReadAllBytes(Path.Combine(root, "deploy", "keycloak", "eshop-realm.dev.json"));
        var devCopy = File.ReadAllBytes(Path.Combine(root, "deploy", "k8s", "keycloak", "dev", "eshop-realm.dev.json"));
        Assert.Equal(devSrc, devCopy);
    }
}
