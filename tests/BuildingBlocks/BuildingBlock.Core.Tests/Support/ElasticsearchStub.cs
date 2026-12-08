using System.IO.Compression;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace BuildingBlock.Core.Tests.Support;

/// <summary>A local HTTP server that answers every request with one canned Elasticsearch response.</summary>
internal sealed class ElasticsearchStub : IAsyncDisposable
{
    private readonly WebApplication _app;

    private ElasticsearchStub(WebApplication app) => _app = app;

    public string Uri => _app.Urls.Single();
    public string LastRequestBody { get; private set; } = string.Empty;
    public string LastRequestQuery { get; private set; } = string.Empty;

    public static async Task<ElasticsearchStub> StartAsync(int statusCode, string responseBody)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var app = builder.Build();
        var stub = new ElasticsearchStub(app);
        app.Run(async context =>
        {
            var body = context.Request.Headers.ContentEncoding == "gzip"
                ? new GZipStream(context.Request.Body, CompressionMode.Decompress)
                : context.Request.Body;
            using var reader = new StreamReader(body);
            stub.LastRequestQuery = context.Request.QueryString.Value ?? string.Empty;
            stub.LastRequestBody = await reader.ReadToEndAsync();
            context.Response.StatusCode = statusCode;
            context.Response.ContentType = "application/json";
            context.Response.Headers["X-Elastic-Product"] = "Elasticsearch";
            await context.Response.WriteAsync(responseBody);
        });
        await app.StartAsync();
        return stub;
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();
}
