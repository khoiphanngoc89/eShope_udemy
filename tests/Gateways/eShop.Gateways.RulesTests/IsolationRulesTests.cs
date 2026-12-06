namespace eShop.Gateways.RulesTests;

public sealed class IsolationRulesTests
{
    [Fact]
    public void GatewayServices_AreClusterIpAndOnlyNginxIsForwarded()
    {
        var gateway = File.ReadAllText(Path.Combine(RepoRoot.Path, "deploy", "k8s", "gateway", "nginx.yaml"))
            + File.ReadAllText(Path.Combine(RepoRoot.Path, "deploy", "k8s", "gateway", "apigateway.yaml"));
        var script = File.ReadAllText(Path.Combine(RepoRoot.Path, "deploy", "k8s", "port-forward-localhost.sh"));
        var catalog = File.ReadAllText(Path.Combine(RepoRoot.Path, "deploy", "k8s", "catalog", "catalogapi.yaml"));

        Assert.DoesNotContain("type: NodePort", gateway, StringComparison.Ordinal);
        Assert.Contains("type: ClusterIP", gateway, StringComparison.Ordinal);
        Assert.Contains("svc/nginx 8088:8080", script, StringComparison.Ordinal);
        Assert.DoesNotContain("svc/catalogapi", script, StringComparison.Ordinal);
        Assert.Contains("type: ClusterIP", catalog, StringComparison.Ordinal);
        Assert.DoesNotContain("nodePort:", catalog, StringComparison.Ordinal);
    }

    [Fact]
    public void NetworkPolicies_RestrictCatalogAndGatewayIngress()
    {
        var gateway = File.ReadAllText(Path.Combine(RepoRoot.Path, "deploy", "k8s", "gateway", "networkpolicies.yaml"));
        var catalog = File.ReadAllText(Path.Combine(RepoRoot.Path, "deploy", "k8s", "catalog", "networkpolicies.yaml"));

        Assert.Contains("name: default-deny-ingress", gateway, StringComparison.Ordinal);
        Assert.Contains("app: nginx", gateway, StringComparison.Ordinal);
        Assert.Contains("app: apigateway", gateway, StringComparison.Ordinal);
        Assert.Contains("role: loadtest", gateway, StringComparison.Ordinal);
        Assert.Contains("port: 9113", gateway, StringComparison.Ordinal);
        Assert.Contains("kubernetes.io/metadata.name: viewer", gateway, StringComparison.Ordinal);
        Assert.Contains("app: catalogapi", catalog, StringComparison.Ordinal);
        Assert.Contains("kubernetes.io/metadata.name: gateway", catalog, StringComparison.Ordinal);
        Assert.Contains("app: apigateway", catalog, StringComparison.Ordinal);
        Assert.DoesNotContain("app: catalogdb", catalog, StringComparison.Ordinal);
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
