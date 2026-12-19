using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Timeouts;
using Yarp.ReverseProxy.Forwarder;

namespace eShop.ApiGateway.Errors;

public sealed class GatewayErrorMiddleware(RequestDelegate next, ILogger<GatewayErrorMiddleware> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly Action<ILogger, Exception?> LogUnhandledGatewayException =
        LoggerMessage.Define(LogLevel.Error, new EventId(1001, nameof(LogUnhandledGatewayException)), "Unhandled gateway exception");

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
            if (!context.Response.HasStarted)
            {
                await HandleResponseAsync(context);
            }
        }
        catch (OperationCanceledException exception)
        {
            logger.LogWarning(exception, "Unhandled gateway cancellation");
            await WriteUpstreamFailureAsync(context, IsRequestTimeoutTriggered(context));
        }
        catch (TimeoutException)
        {
            await WriteUpstreamFailureAsync(context, true);
        }
        catch (Exception exception)
        {
            LogUnhandledGatewayException(logger, exception);
            await WriteUpstreamFailureAsync(context, false);
        }
    }

    private static Task HandleResponseAsync(HttpContext context)
    {
        var status = context.Response.StatusCode;
        if (status == StatusCodes.Status403Forbidden)
        {
            return WriteAsync(context, status, "forbidden", "The caller is not allowed to access this resource");
        }

        if (status == StatusCodes.Status401Unauthorized)
        {
            return WriteAsync(context, status, "unauthorized", "Authentication is required");
        }

        var feature = context.Features.Get<IForwarderErrorFeature>();
        return feature is null
            ? Task.CompletedTask
            : WriteUpstreamFailureAsync(context, IsTimeout(context, feature));
    }

    private static bool IsTimeout(HttpContext context, IForwarderErrorFeature feature) =>
        feature.Error == ForwarderError.RequestTimedOut
        || feature.Exception is TimeoutException
        || IsRequestTimeoutTriggered(context);

    private static bool IsRequestTimeoutTriggered(HttpContext context) =>
        context.Features.Get<IHttpRequestTimeoutFeature>()?.RequestTimeoutToken.IsCancellationRequested == true;

    private static Task WriteUpstreamFailureAsync(HttpContext context, bool timedOut) => timedOut
        ? WriteAsync(context, StatusCodes.Status504GatewayTimeout, "upstream_timeout", "The upstream service timed out")
        : WriteAsync(context, StatusCodes.Status502BadGateway, "upstream_unavailable", "The upstream service is unavailable");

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
