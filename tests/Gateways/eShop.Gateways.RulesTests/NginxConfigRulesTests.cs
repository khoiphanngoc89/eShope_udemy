namespace eShop.Gateways.RulesTests;

public sealed class NginxConfigRulesTests
{
    [Fact]
    public void NginxConfig_ProxiesHealthAndDefinesGatewayErrors()
    {
        var gateway = Path.Combine(RepoRoot.Path, "deploy", "k8s", "gateway");
        var config = File.ReadAllText(Path.Combine(gateway, "nginx.conf")) + File.ReadAllText(Path.Combine(gateway, "locations.conf"));

        Assert.Contains("proxy_pass http://apigateway:8080", config, StringComparison.Ordinal);
        Assert.Contains("location = /health", config, StringComparison.Ordinal);
        Assert.Contains("location = /ready", config, StringComparison.Ordinal);
        foreach (var status in new[] { "404", "413", "429", "502 503", "504" })
        {
            Assert.Contains($"error_page {status}", config, StringComparison.Ordinal);
        }
        foreach (var code in new[] { "route_not_found", "payload_too_large", "rate_limited", "upstream_unavailable", "upstream_timeout" })
        {
            Assert.Contains(code, config, StringComparison.Ordinal);
        }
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
