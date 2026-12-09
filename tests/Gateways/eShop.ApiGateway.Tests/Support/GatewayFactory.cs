using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace eShop.ApiGateway.Tests.Support;

public sealed class GatewayFactory : WebApplicationFactory<Program>
{
    private readonly WebApplication _downstream;
    public int Calls { get; private set; }
    public string? LastTraceParent { get; private set; }
    public IDictionary<string, string> LastHeaders { get; } = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    public ConcurrentQueue<string> CapturedLogs { get; } = new();
    public const string TestSigningKey = "gateway-test-signing-key-that-is-long-enough-for-hmac-sha256";

    private readonly bool _downstreamUnavailable;

    private readonly string _environment;
    private readonly string? _metadataAddress;
    private readonly bool _useTestSigningKey;

    public GatewayFactory(Func<HttpContext, Task>? response = null, bool downstreamUnavailable = false, string environment = "Development", string? metadataAddress = null, bool useTestSigningKey = true)
    {
        _downstreamUnavailable = downstreamUnavailable;
        _environment = environment;
        _metadataAddress = metadataAddress;
        _useTestSigningKey = useTestSigningKey;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        _downstream = builder.Build();
        _downstream.Run(async context =>
        {
            Calls++;
            LastTraceParent = context.Request.Headers.TraceParent.ToString();
            foreach (var header in context.Request.Headers)
            {
                LastHeaders[header.Key] = header.Value.ToString();
            }
            if (_downstreamUnavailable)
            {
                context.Abort();
                return;
            }
            if (response is not null)
            {
                await response(context);
                return;
            }

            context.Response.StatusCode = 202;
            context.Response.Headers["X-Downstream"] = "preserved";
            await context.Response.WriteAsync(context.Request.Path);
        });
        _downstream.StartAsync().GetAwaiter().GetResult();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_environment);
        builder.ConfigureLogging(logging => logging.AddProvider(new CaptureLoggerProvider(CapturedLogs)));
        var address = _downstream.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        builder.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ReverseProxy:Routes:catalog:ClusterId"] = "catalog",
                ["ReverseProxy:Routes:catalog:Match:Path"] = "/api/catalog/{**catch-all}",
                ["ReverseProxy:Routes:catalog:Transforms:0:PathRemovePrefix"] = "/api/catalog",
                ["ReverseProxy:Routes:catalog:Timeout"] = "00:00:02",
                ["ReverseProxy:Routes:catalog:AuthorizationPolicy"] = "default",
                ["ReverseProxy:Routes:catalog:Order"] = "100",
                ["ReverseProxy:Routes:catalog-read:ClusterId"] = "catalog",
                ["ReverseProxy:Routes:catalog-read:Match:Path"] = "/api/catalog/products",
                ["ReverseProxy:Routes:catalog-read:Match:Methods:0"] = "GET",
                ["ReverseProxy:Routes:catalog-read:Transforms:0:PathRemovePrefix"] = "/api/catalog",
                ["ReverseProxy:Routes:catalog-read:AuthorizationPolicy"] = "catalog.read",
                ["ReverseProxy:Routes:catalog-read:Timeout"] = "00:00:02",
                ["ReverseProxy:Routes:catalog-read-id:ClusterId"] = "catalog",
                ["ReverseProxy:Routes:catalog-read-id:Match:Path"] = "/api/catalog/products/{id}",
                ["ReverseProxy:Routes:catalog-read-id:Match:Methods:0"] = "GET",
                ["ReverseProxy:Routes:catalog-read-id:Transforms:0:PathRemovePrefix"] = "/api/catalog",
                ["ReverseProxy:Routes:catalog-read-id:AuthorizationPolicy"] = "catalog.read",
                ["ReverseProxy:Routes:catalog-read-id:Timeout"] = "00:00:02",
                ["ReverseProxy:Routes:catalog-create:ClusterId"] = "catalog",
                ["ReverseProxy:Routes:catalog-create:Match:Path"] = "/api/catalog/products",
                ["ReverseProxy:Routes:catalog-create:Match:Methods:0"] = "POST",
                ["ReverseProxy:Routes:catalog-create:AuthorizationPolicy"] = "catalog.write",
                ["ReverseProxy:Routes:catalog-create:Order"] = "0",
                ["ReverseProxy:Routes:catalog-create:Transforms:0:PathRemovePrefix"] = "/api/catalog",
                ["ReverseProxy:Routes:catalog-update:ClusterId"] = "catalog",
                ["ReverseProxy:Routes:catalog-update:Match:Path"] = "/api/catalog/products/{id}",
                ["ReverseProxy:Routes:catalog-update:Match:Methods:0"] = "PUT",
                ["ReverseProxy:Routes:catalog-update:AuthorizationPolicy"] = "catalog.write",
                ["ReverseProxy:Routes:catalog-update:Order"] = "0",
                ["ReverseProxy:Routes:catalog-update:Transforms:0:PathRemovePrefix"] = "/api/catalog",
                ["ReverseProxy:Routes:catalog-import:ClusterId"] = "catalog",
                ["ReverseProxy:Routes:catalog-import:Match:Path"] = "/api/catalog/products/import",
                ["ReverseProxy:Routes:catalog-import:Match:Methods:0"] = "POST",
                ["ReverseProxy:Routes:catalog-import:AuthorizationPolicy"] = "catalog.import",
                ["ReverseProxy:Routes:catalog-import:Order"] = "0",
                ["ReverseProxy:Routes:catalog-import:Transforms:0:PathRemovePrefix"] = "/api/catalog",
                ["ReverseProxy:Clusters:catalog:Destinations:catalog:Address"] = address + "/",
                ["ReverseProxy:Clusters:keycloak:Destinations:keycloak:Address"] = address + "/",
                ["Security:Issuer"] = "https://issuer.test",
                ["Security:Audience"] = "eshop-api",
                ["Security:RequireHttpsMetadata"] = "false",
                ["Security:TestSigningKey"] = _useTestSigningKey ? TestSigningKey : null,
                ["Security:MetadataAddress"] = _metadataAddress ?? (_useTestSigningKey ? string.Empty : "http://127.0.0.1:1/metadata")
            }));
    }

    public static string CreateToken(string audience = "eshop-api", DateTime? expires = null, string issuer = "https://issuer.test", params string[] roles)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSigningKey));
        var tokenExpiry = expires ?? DateTime.UtcNow.AddMinutes(5);
        var rolesJson = System.Text.Json.JsonSerializer.Serialize(new { roles });
        var token = new JwtSecurityToken(issuer, audience, [new Claim("sub", "gateway-test"), new Claim("realm_access", rolesJson)],
            notBefore: tokenExpiry < DateTime.UtcNow ? tokenExpiry.AddMinutes(-5) : DateTime.UtcNow.AddMinutes(-1), expires: tokenExpiry,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _downstream.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
    }
}
