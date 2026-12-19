using System.Net.Http.Headers;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BuildingBlock.Security.Forwarding;

public sealed class ForwardUserTokenHandler(
    IHttpContextAccessor accessor,
    IOptions<SecurityOptions> options,
    ILogger<ForwardUserTokenHandler> logger) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Authorization = null;
        var host = request.RequestUri?.Host;
        if (host is not null && IsAllowed(host))
        {
            var incoming = accessor.HttpContext?.Request.Headers.Authorization.ToString();
            if (!string.IsNullOrWhiteSpace(incoming) && AuthenticationHeaderValue.TryParse(incoming, out var value))
            {
                request.Headers.Authorization = value;
            }
        }
        else
        {
            logger.LogDebug("User token not forwarded to {Host}: host is not in Security:ForwardTo", host);
        }

        return base.SendAsync(request, cancellationToken);
    }

    private bool IsAllowed(string host) => options.Value.ForwardTo.Any(pattern =>
        pattern.StartsWith('*')
            ? host.EndsWith(pattern[1..], StringComparison.OrdinalIgnoreCase)
            : string.Equals(host, pattern, StringComparison.OrdinalIgnoreCase));
}
