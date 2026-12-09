namespace eShop.Gateways.RulesTests;

public sealed class OperabilityRulesTests
{
    [Fact]
    public void GatewayAndCatalogDeployments_AreReadyAndRollSafely()
    {
        var root = RepoRoot.Path;
        var nginx = File.ReadAllText(Path.Combine(root, "deploy", "k8s", "gateway", "nginx.yaml"));
        var gateway = File.ReadAllText(Path.Combine(root, "deploy", "k8s", "gateway", "apigateway.yaml"));
        var catalog = File.ReadAllText(Path.Combine(root, "deploy", "k8s", "catalog", "catalogapi.yaml"));
        var catalogDeployment = catalog.Split("---", StringSplitOptions.TrimEntries)[0];
        var catalogService = catalog.Split("---", StringSplitOptions.TrimEntries)[1];

        foreach (var deployment in new[] { nginx, gateway })
        {
            Assert.Contains("readinessProbe:", deployment, StringComparison.Ordinal);
            Assert.Contains("livenessProbe:", deployment, StringComparison.Ordinal);
            Assert.Contains("type: RollingUpdate", deployment, StringComparison.Ordinal);
            Assert.Contains("maxUnavailable: 0", deployment, StringComparison.Ordinal);
            Assert.Contains("maxSurge: 1", deployment, StringComparison.Ordinal);
            Assert.Contains("terminationGracePeriodSeconds: 30", deployment, StringComparison.Ordinal);
            Assert.Contains("preStop:", deployment, StringComparison.Ordinal);
            Assert.Contains("seconds: 10", deployment, StringComparison.Ordinal);
        }

        Assert.Contains("readinessProbe:", catalogDeployment, StringComparison.Ordinal);
        Assert.Contains("name: catalogapi", catalogService, StringComparison.Ordinal);
        Assert.Contains("selector:", catalogService, StringComparison.Ordinal);
        Assert.Contains("app: catalogapi", catalogService, StringComparison.Ordinal);
    }

    [Fact]
    public void GatewayMetricsAndLogs_AreCollectedWithoutDuplicateYarpLogs()
    {
        var root = RepoRoot.Path;
        var nginx = File.ReadAllText(Path.Combine(root, "deploy", "k8s", "gateway", "nginx.yaml"));
        var prometheus = File.ReadAllText(Path.Combine(root, "deploy", "k8s", "viewer", "prometheus.yaml"));
        var alloy = File.ReadAllText(Path.Combine(root, "deploy", "k8s", "viewer", "config.alloy"));
        var appsettings = File.ReadAllText(Path.Combine(root, "src", "Gateways", "eShop.ApiGateway", "appsettings.json"));

        Assert.Contains("name: nginx-exporter", nginx, StringComparison.Ordinal);
        Assert.Contains("containerPort: 9113", nginx, StringComparison.Ordinal);
        Assert.Contains("nginx.gateway.svc:9113", prometheus, StringComparison.Ordinal);
        Assert.Contains("\"gateway\"", alloy, StringComparison.Ordinal);
        Assert.Contains("apigateway", alloy, StringComparison.Ordinal);
        Assert.Contains("catalogapi.catalog.svc", appsettings, StringComparison.Ordinal);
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
