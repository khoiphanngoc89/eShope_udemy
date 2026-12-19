using System.Text.RegularExpressions;

namespace eShop.Gateways.RulesTests;

public sealed class NginxTraceRulesTests
{
    [Fact]
    public void NginxConfig_DoesNotOverwriteTraceHeadersAndLogsJsonTraceFields()
    {
        var config = File.ReadAllText(Path.Combine(RepoRoot.Path, "deploy", "k8s", "gateway", "nginx.conf"));

        Assert.DoesNotMatch(
            new Regex(@"proxy_set_header\s+(traceparent|tracestate)\b", RegexOptions.IgnoreCase),
            config);

        Assert.Contains("log_format json_trace escape=json", config, StringComparison.Ordinal);
        Assert.Contains("access_log /dev/stdout json_trace;", config, StringComparison.Ordinal);
        Assert.Contains("$http_traceparent", config, StringComparison.Ordinal);
        Assert.Contains("$upstream_http_x_trace_id", config, StringComparison.Ordinal);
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
