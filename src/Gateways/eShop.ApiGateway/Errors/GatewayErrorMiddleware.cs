using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Timeouts;
using Yarp.ReverseProxy.Forwarder;

namespace eShop.ApiGateway.Errors;

public sealed class GatewayErrorMiddleware(RequestDelegate next, ILogger<GatewayErrorMiddleware> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
            if (context.Response.HasStarted)
            {
                return;
            }

            if (context.Response.StatusCode is StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden)
            {
                var forbidden = context.Response.StatusCode == StatusCodes.Status403Forbidden;
                await WriteAsync(context, context.Response.StatusCode,
                    forbidden ? "forbidden" : "unauthorized",
                    forbidden ? "The caller is not allowed to access this resource" : "Authentication is required");
                return;
            }

            var feature = context.Features.Get<IForwarderErrorFeature>();
            if (feature is not null)
            {
                var timeout = feature.Error == ForwarderError.RequestTimedOut
                    || feature.Exception is TimeoutException
                    || context.Features.Get<IHttpRequestTimeoutFeature>()?.RequestTimeoutToken.IsCancellationRequested == true;
                await WriteAsync(context, timeout ? StatusCodes.Status504GatewayTimeout : StatusCodes.Status502BadGateway,
                    timeout ? "upstream_timeout" : "upstream_unavailable",
                    timeout ? "The upstream service timed out" : "The upstream service is unavailable");
            }
        }
        catch (OperationCanceledException exception)
        {
            logger.LogWarning(exception, "Unhandled gateway cancellation");
            var timedOut = context.Features.Get<IHttpRequestTimeoutFeature>()?.RequestTimeoutToken.IsCancellationRequested == true;
            await WriteAsync(context, timedOut ? StatusCodes.Status504GatewayTimeout : StatusCodes.Status502BadGateway,
                timedOut ? "upstream_timeout" : "upstream_unavailable",
                timedOut ? "The upstream service timed out" : "The upstream service is unavailable");
        }
        catch (TimeoutException)
        {
            await WriteAsync(context, StatusCodes.Status504GatewayTimeout, "upstream_timeout", "The upstream service timed out");
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unhandled gateway exception");
            await WriteAsync(context, StatusCodes.Status502BadGateway, "upstream_unavailable", "The upstream service is unavailable");
        }
    }

    internal static Task WriteAsync(HttpContext context, int status, string code, string message)
    {
        context.Response.Clear();
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json";
        return JsonSerializer.SerializeAsync(context.Response.Body,
            new GatewayErrorResponse(new GatewayError(code, message, Activity.Current?.TraceId.ToString())), JsonOptions,
            CancellationToken.None);
    }
}

public static class GatewayErrorApplicationBuilderExtensions
{
    public static IApplicationBuilder UseGatewayErrors(this IApplicationBuilder app) => app.UseMiddleware<GatewayErrorMiddleware>();
}

public static class GatewayErrorEndpoints
{
    public static IResult NotFound(HttpContext context) => Results.Json(
        new GatewayErrorResponse(new GatewayError("route_not_found", "No route matches the request", Activity.Current?.TraceId.ToString())),
        statusCode: StatusCodes.Status404NotFound);
}
