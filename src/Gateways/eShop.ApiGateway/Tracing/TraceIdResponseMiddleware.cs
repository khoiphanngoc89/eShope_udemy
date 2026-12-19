using System.Diagnostics;

namespace eShop.ApiGateway.Tracing;

public sealed class TraceIdResponseMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var traceId = Activity.Current?.TraceId.ToString();
        context.Response.OnStarting(() =>
        {
            if (traceId is not null)
            {
                context.Response.Headers["X-Trace-Id"] = traceId;
            }

            return Task.CompletedTask;
        });

        await next(context);
    }
}
