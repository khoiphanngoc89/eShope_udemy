using System.Text.RegularExpressions;
using Xunit;

namespace eShop.Gateways.RulesTests;

public sealed class NginxPolicyRulesTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "eShop.slnx")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new InvalidOperationException("Repository root (eShop.slnx) not found.");
    }

    private static string ReadGatewayFile(string name)
        => File.ReadAllText(Path.Combine(RepoRoot(), "deploy", "k8s", "gateway", name));

    [Fact]
    public void Nginx_sets_client_max_body_size_and_rate_limiting_from_included_files()
    {
        var nginxConf = ReadGatewayFile("nginx.conf");
        var limitsConf = ReadGatewayFile("limits.conf");
        var limitReqConf = ReadGatewayFile("limit-req.conf");
        var locationsConf = ReadGatewayFile("locations.conf");

        Assert.Matches(@"client_max_body_size\s+\d+[kmgKMG]?;", nginxConf);
        Assert.Contains("limit_req_status 429;", nginxConf);
        Assert.Contains("include /etc/nginx/limits/limits.conf;", nginxConf);
        Assert.DoesNotContain("rate=", nginxConf);

        Assert.Contains("limit_req_zone $binary_remote_addr", limitsConf);
        Assert.Matches(@"rate=\d+r/s;", limitsConf);

        Assert.Contains("include /etc/nginx/limits/limit-req.conf;", locationsConf);
        Assert.Matches(@"limit_req\s+zone=\w+\s+burst=\d+", limitReqConf);
        Assert.Contains("add_header Retry-After", locationsConf);
    }

    [Fact]
    public void Nginx_clears_reserved_headers_and_overwrites_forwarded_for()
    {
        var locationsConf = ReadGatewayFile("locations.conf");

        Assert.Contains("proxy_set_header X-Forwarded-For $remote_addr;", locationsConf);
        Assert.Contains("proxy_set_header X-Forwarded-User \"\";", locationsConf);
        Assert.Contains("proxy_set_header X-User-Id \"\";", locationsConf);
        Assert.Contains("proxy_set_header X-User-Roles \"\";", locationsConf);
        Assert.Contains("proxy_set_header X-Internal-Route \"\";", locationsConf);
    }

    [Fact]
    public void Nginx_includes_configurable_trusted_proxies_file()
    {
        var nginxConf = ReadGatewayFile("nginx.conf");
        var trustedProxies = ReadGatewayFile("trusted-proxies.conf");

        Assert.Contains("include /etc/nginx/limits/trusted-proxies.conf;", nginxConf);
        Assert.Contains("set_real_ip_from", trustedProxies);
    }

    [Fact]
    public void Nginx_access_log_uses_uri_and_excludes_sensitive_variables()
    {
        var nginxConf = ReadGatewayFile("nginx.conf");

        Assert.Contains("\"uri\":\"$uri\"", nginxConf);
        Assert.DoesNotMatch(new Regex(@"\$request\b"), nginxConf);
        Assert.DoesNotContain("$args", nginxConf);
        Assert.DoesNotContain("$query_string", nginxConf);
        Assert.DoesNotContain("$http_authorization", nginxConf);
        Assert.DoesNotContain("$http_cookie", nginxConf);
    }

    [Fact]
    public void Nginx_configures_tls_listener_on_8443_with_modern_protocols()
    {
        var nginxConf = ReadGatewayFile("nginx.conf");

        Assert.Contains("listen 8443 ssl;", nginxConf);
        Assert.Contains("ssl_protocols TLSv1.2 TLSv1.3;", nginxConf);
        Assert.DoesNotContain("TLSv1 ", nginxConf);
        Assert.DoesNotContain("TLSv1.1", nginxConf);
        Assert.Contains("ssl_certificate /etc/nginx/tls/tls.crt;", nginxConf);
        Assert.Contains("ssl_certificate_key /etc/nginx/tls/tls.key;", nginxConf);
    }
}
