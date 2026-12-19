using Serilog.Core;
using Serilog.Events;
using System.Text.RegularExpressions;

namespace BuildingBlock.Logging.Enrichers;

internal sealed class SensitiveDataEnricher : ILogEventEnricher
{
    private static readonly string[] Tokens =
        ["Password", "Secret", "Token", "ConnectionString", "Authorization"];

    private readonly HashSet<string> _headerNames;
    private readonly HashSet<string> _queryNames;

    public SensitiveDataEnricher(IEnumerable<string>? headers = null, IEnumerable<string>? queryNames = null)
    {
        _headerNames = (headers ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _queryNames = (queryNames ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        foreach (var name in logEvent.Properties.Keys.ToArray())
        {
            if (_headerNames.Contains(name) || Tokens.Any(token => name.Contains(token, StringComparison.OrdinalIgnoreCase)))
            {
                logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty(name, "***"));
                continue;
            }

            var property = logEvent.Properties[name];
            if (property is ScalarValue { Value: string queryString } && name == "QueryString" && _queryNames.Count > 0)
            {
                var maskedQuery = RedactQuery(queryString);
                if (!string.Equals(queryString, maskedQuery, StringComparison.Ordinal))
                {
                    logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty(name, maskedQuery));
                }
            }
            else if (property is ScalarValue { Value: string text })
            {
                var redacted = RedactUrls(text);
                if (!string.Equals(text, redacted, StringComparison.Ordinal))
                {
                    logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty(name, redacted));
                }
            }
        }
    }

    private string RedactQuery(string query) => string.Join('&', query.Split('&').Select(pair =>
    {
        var parts = pair.Split('=', 2);
        return _queryNames.Contains(Uri.UnescapeDataString(parts[0].TrimStart('?'))) ? parts[0] + "=***" : pair;
    }));

    private string RedactUrls(string value)
    {
        foreach (Match match in Regex.Matches(value, @"https?://[^\s\""'<>]+", RegexOptions.IgnoreCase))
        {
            if (!Uri.TryCreate(match.Value, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Query)) continue;
            var pairs = uri.Query.TrimStart('?').Split('&').Select(pair =>
            {
                var parts = pair.Split('=', 2);
                var key = Uri.UnescapeDataString(parts[0]);
                return _queryNames.Contains(key) ? parts[0] + "=***" : pair;
            });
            value = value.Replace(match.Value, match.Value[..match.Value.IndexOf('?')] + "?" + string.Join('&', pairs), StringComparison.Ordinal);
        }
        return value;
    }
}
