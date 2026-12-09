using BuildBlock.Logging.Extensions;
using BuildBlock.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using OpenTelemetry.Metrics;
using System.Threading.RateLimiting;
using eShop.ApiGateway.Errors;
using eShop.ApiGateway.Masking;
using eShop.ApiGateway.Tracing;
using Yarp.ReverseProxy;
using Yarp.ReverseProxy.Transforms;

var builder = WebApplication.CreateBuilder(args);
builder.AddAppLogging();
if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
{
    builder.Services.AddOpenTelemetry()
        .WithMetrics(metrics => metrics
            .AddMeter("Microsoft.AspNetCore.Hosting", "Yarp.ReverseProxy", "System.Net.Http")
            .AddOtlpExporter());
}
builder.Services.AddRequestTimeouts();
builder.Services.AddEShopAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    options.AddPolicy("public", policy => policy.RequireAssertion(_ => true));
});
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, GatewayAuthorizationResultHandler>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = "1";
        await context.HttpContext.Response.WriteAsJsonAsync(
            new GatewayErrorResponse(new GatewayError("rate_limited", "Too many requests", System.Diagnostics.Activity.Current?.TraceId.ToString())),
            cancellationToken);
    };
    options.AddFixedWindowLimiter("gateway-default", limiter =>
    {
        limiter.PermitLimit = builder.Configuration.GetValue("RateLimiting:PermitLimit", 600000);
        limiter.Window = TimeSpan.FromSeconds(builder.Configuration.GetValue("RateLimiting:WindowSeconds", 60));
        limiter.QueueLimit = 0;
    });
});
builder.Services.AddReverseProxy().LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddTransforms(transformBuilder => transformBuilder.AddRequestTransform(context =>
    {
        var reserved = builder.Configuration.GetSection("Gateway:ReservedHeaders").Get<string[]>() ?? [];
        foreach (var name in context.ProxyRequest.Headers.Select(header => header.Key).ToArray())
        {
            if (reserved.Any(pattern => HeaderPatternMatches(pattern, name)))
            {
                context.ProxyRequest.Headers.Remove(name);
            }
        }
        return ValueTask.CompletedTask;
    }));

var app = builder.Build();
app.UseRouting();
app.UseMiddleware<TraceIdResponseMiddleware>();
app.UseMiddleware<QueryRedactionMiddleware>();
app.UseRequestTimeouts();
app.UseGatewayErrors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/health", () => Results.Text("ok")).AllowAnonymous();
app.MapGet("/ready", () => Results.Ok()).AllowAnonymous();
app.MapReverseProxy();
app.MapFallback(GatewayErrorEndpoints.NotFound).AllowAnonymous();
app.Run();

static bool HeaderPatternMatches(string pattern, string name) => pattern.EndsWith('*')
    ? name.StartsWith(pattern[..^1], StringComparison.OrdinalIgnoreCase)
    : string.Equals(pattern, name, StringComparison.OrdinalIgnoreCase);

public partial class Program;
