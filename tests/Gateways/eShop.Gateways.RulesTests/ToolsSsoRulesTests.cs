using System.Text.Json;

namespace eShop.Gateways.RulesTests;

public sealed class ToolsSsoRulesTests
{
    private static readonly string[] ToolClients = ["grafana", "kafka-ui", "kibana-proxy"];

    [Fact]
    public void DevRealm_ToolClientsUseAdministratorFlowAndRolesMapper()
    {
        using var realm = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot.Path, "deploy", "keycloak", "eshop-realm.dev.json")));
        var root = realm.RootElement;
        var flow = root.GetProperty("authenticationFlows").EnumerateArray()
            .Single(item => item.GetProperty("alias").GetString() == "administrator-only browser");
        var flowId = flow.GetProperty("id").GetString();
        var denyFlow = root.GetProperty("authenticationFlows").EnumerateArray()
            .Single(item => item.GetProperty("alias").GetString() == "administrator-only deny");
        Assert.Contains(denyFlow.GetProperty("authenticationExecutions").EnumerateArray(), execution =>
            execution.GetProperty("authenticator").GetString() == "conditional-user-role");
        var roleConfig = root.GetProperty("authenticatorConfig").EnumerateArray()
            .Single(item => item.GetProperty("alias").GetString() == "not-administrator").GetProperty("config");
        Assert.Equal("Administrator", roleConfig.GetProperty("condUserRole").GetString());
        Assert.Equal("true", roleConfig.GetProperty("negate").GetString());

        var clients = root.GetProperty("clients").EnumerateArray().ToDictionary(
            item => item.GetProperty("clientId").GetString()!, item => item);
        var expectedRedirects = new Dictionary<string, string>
        {
            ["grafana"] = "http://localhost:3000/login/generic_oauth",
            ["kafka-ui"] = "http://localhost:8080/login/oauth2/code/keycloak",
            ["kibana-proxy"] = "http://localhost:5601/oauth2/callback"
        };
        foreach (var clientId in ToolClients)
        {
            var client = clients[clientId];
            Assert.Equal(flowId, client.GetProperty("authenticationFlowBindingOverrides").GetProperty("browser").GetString());
            Assert.Contains(client.GetProperty("redirectUris").EnumerateArray(), uri => uri.GetString() == expectedRedirects[clientId]);
            Assert.Contains(client.GetProperty("protocolMappers").EnumerateArray(), mapper =>
                mapper.GetProperty("name").GetString() == "roles" &&
                mapper.GetProperty("config").GetProperty("claim.name").GetString() == "roles");
        }

        var cli = clients["eshop-dev-cli"];
        var scopes = cli.GetProperty("defaultClientScopes").EnumerateArray().Select(scope => scope.GetString());
        Assert.DoesNotContain("profile", scopes);
        Assert.DoesNotContain("email", scopes);
    }

    [Fact]
    public void BaseRealmHasNoToolClientsSecretsOrAdministratorOnlyFlow_AndCopiesMatch()
    {
        var basePath = Path.Combine(RepoRoot.Path, "deploy", "keycloak", "eshop-realm.json");
        var baseJson = File.ReadAllText(basePath);
        using var realm = JsonDocument.Parse(baseJson);
        var clients = realm.RootElement.GetProperty("clients").EnumerateArray().ToList();
        Assert.DoesNotContain(clients, client => ToolClients.Contains(client.GetProperty("clientId").GetString()));
        Assert.DoesNotContain("\"secret\"", baseJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("administrator-only browser", baseJson, StringComparison.Ordinal);
        Assert.Equal(File.ReadAllBytes(basePath), File.ReadAllBytes(Path.Combine(RepoRoot.Path, "deploy", "k8s", "keycloak", "base", "eshop-realm.json")));
        Assert.Equal(File.ReadAllBytes(Path.Combine(RepoRoot.Path, "deploy", "keycloak", "eshop-realm.dev.json")),
            File.ReadAllBytes(Path.Combine(RepoRoot.Path, "deploy", "k8s", "keycloak", "dev", "eshop-realm.dev.json")));
    }

    [Fact]
    public void ToolManifestsUseExplicitOidcEndpointsAndKeepSecretsOutOfYaml()
    {
        var root = RepoRoot.Path;
        var grafana = File.ReadAllText(Path.Combine(root, "deploy", "k8s", "viewer", "lgtm.yaml"));
        var kafka = File.ReadAllText(Path.Combine(root, "deploy", "k8s", "search", "kafka-ui.yaml"));
        var proxy = File.ReadAllText(Path.Combine(root, "deploy", "k8s", "search", "oauth2-proxy-kibana.yaml"));
        foreach (var manifest in new[] { grafana, kafka, proxy })
        {
            Assert.Contains("keycloak.identity.svc:8080/auth/", manifest, StringComparison.Ordinal);
            Assert.Contains("localhost:8088/auth/", manifest, StringComparison.Ordinal);
            Assert.DoesNotContain("localhost:8180", manifest, StringComparison.Ordinal);
            Assert.Contains("Administrator", manifest, StringComparison.Ordinal);
        }
        Assert.Contains("GF_AUTH_GENERIC_OAUTH_ROLE_ATTRIBUTE_PATH", grafana, StringComparison.Ordinal);
        Assert.Contains("GrafanaAdmin", grafana, StringComparison.Ordinal);
        Assert.Contains("GF_AUTH_GENERIC_OAUTH_ALLOW_ASSIGN_GRAFANA_ADMIN", grafana, StringComparison.Ordinal);
        Assert.Contains("JWKSETURI", kafka, StringComparison.Ordinal);
        Assert.DoesNotContain("issuer-uri", kafka, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("--skip-oidc-discovery", proxy, StringComparison.Ordinal);

        using var devRealm = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "deploy", "keycloak", "eshop-realm.dev.json")));
        var toolSecrets = devRealm.RootElement.GetProperty("clients").EnumerateArray()
            .Where(client => ToolClients.Contains(client.GetProperty("clientId").GetString()))
            .Select(client => client.GetProperty("secret").GetString()!);
        var yamlFiles = Directory.EnumerateFiles(Path.Combine(root, "deploy", "k8s"), "*.yaml", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(Path.Combine(root, "deploy", "k8s"), "*.yml", SearchOption.AllDirectories));
        var trackedYaml = string.Join("\n", yamlFiles.Select(File.ReadAllText));
        foreach (var secret in toolSecrets)
            Assert.DoesNotContain(secret, trackedYaml, StringComparison.Ordinal);
    }

    [Fact]
    public void KibanaIsClusterIpAndOnlyProxyCanReachIt_KeycloakAllowsToolNamespaces()
    {
        var root = RepoRoot.Path;
        var kibana = File.ReadAllText(Path.Combine(root, "deploy", "k8s", "search", "kibana.yaml"));
        var proxy = File.ReadAllText(Path.Combine(root, "deploy", "k8s", "search", "oauth2-proxy-kibana.yaml"));
        var keycloakPolicy = File.ReadAllText(Path.Combine(root, "deploy", "k8s", "keycloak", "base", "networkpolicies.yaml"));
        Assert.Contains("type: ClusterIP", kibana, StringComparison.Ordinal);
        Assert.DoesNotContain("nodePort:", kibana, StringComparison.Ordinal);
        Assert.Contains("name: kibana-proxy-only", proxy, StringComparison.Ordinal);
        Assert.Contains("app: kibana", proxy, StringComparison.Ordinal);
        Assert.Contains("app: oauth2-proxy-kibana", proxy, StringComparison.Ordinal);
        Assert.Contains("kubernetes.io/metadata.name: viewer", keycloakPolicy, StringComparison.Ordinal);
        Assert.Contains("kubernetes.io/metadata.name: search", keycloakPolicy, StringComparison.Ordinal);
    }

    [Fact]
    public void SecretScriptsUseLfLineEndings()
    {
        foreach (var script in new[] { "scripts/gen-tools-secrets.sh", "scripts/tools-sso-check.sh" })
            Assert.DoesNotContain((byte)0x0d, File.ReadAllBytes(Path.Combine(RepoRoot.Path, script)));
    }

    private static class RepoRoot
    {
        public static string Path
        {
            get
            {
                for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
                    if (File.Exists(System.IO.Path.Combine(dir.FullName, "eShop.slnx"))) return dir.FullName;
                throw new InvalidOperationException("Could not locate repository root.");
            }
        }
    }
}
