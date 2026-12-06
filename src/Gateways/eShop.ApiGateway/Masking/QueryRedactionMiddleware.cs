using System.Diagnostics;
using Microsoft.AspNetCore.WebUtilities;

namespace eShop.ApiGateway.Masking;

public sealed class QueryRedactionMiddleware(RequestDelegate next, IConfiguration configuration, ILogger<QueryRedactionMiddleware> logger)
{
    private readonly HashSet<string> _names = (configuration.GetSection("Gateway:RedactQueryParameters").Get<string[]>() ?? [])
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public async Task InvokeAsync(HttpContext context)
    {
        var activity = Activity.Current;
        var sanitized = context.Request.QueryString.HasValue ? Redact(context.Request.QueryString.Value!) : string.Empty;
        var url = $"{context.Request.Scheme}://{context.Request.Host}{context.Request.Path}{sanitized}";
        if (activity is not null && context.Request.QueryString.HasValue)
        {
            activity.SetTag("url.query", sanitized.TrimStart('?'));
            activity.SetTag("http.url", url);
        }
        logger.LogInformation("Gateway request {Url}", url);

        await next(context);
    }

    private string Redact(string query)
    {
        var values = QueryHelpers.ParseQuery(query);
        var pairs = values.SelectMany(pair => pair.Value.Select(value =>
            $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(_names.Contains(pair.Key) ? "***" : value ?? string.Empty)}"));
        return "?" + string.Join('&', pairs);
    }
}
