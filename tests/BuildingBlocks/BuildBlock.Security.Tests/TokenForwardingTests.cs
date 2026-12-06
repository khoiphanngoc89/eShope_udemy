using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using BuildBlock.Security.Forwarding;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BuildBlock.Security.Tests;

public sealed class TokenForwardingTests : IAsyncLifetime
{
    private const string Key = "security-test-signing-key-long-enough-for-hmac-sha256";
    private readonly CapturingLoggerProvider _logs = new();
    private WebApplication _serviceB = null!;
    private WebApplication _serviceA = null!;
    private HttpClient _clientA = null!;

    public async Task InitializeAsync()
    {
        _serviceB = Build(builder => { }, app =>
        {
            app.MapGet("/whoami", (HttpContext context) => Results.Json(new
            {
                sub = context.User.FindFirstValue("sub"),
                roles = context.User.FindAll(ClaimTypes.Role).Select(c => c.Value).Order().ToArray(),
                userIdHeader = context.Request.Headers["X-User-Id"].ToString()
            })).RequireAuthorization();
        });
        await _serviceB.StartAsync();
        var handlerB = _serviceB.GetTestServer().CreateHandler();

        _serviceA = Build(builder =>
        {
            builder.Services.AddHttpClient("b", client => client.BaseAddress = new Uri("http://b.svc/"))
                .ConfigurePrimaryHttpMessageHandler(() => handlerB)
                .AddUserTokenForwarding();
            builder.Services.AddHttpClient("outside", client => client.BaseAddress = new Uri("http://other.example/"))
                .ConfigurePrimaryHttpMessageHandler(() => handlerB)
                .AddUserTokenForwarding();
        }, app =>
        {
            app.MapGet("/call/{client}", async (string client, IHttpClientFactory factory, HttpContext context) =>
            {
                using var response = await factory.CreateClient(client).GetAsync("/whoami");
                context.Response.StatusCode = (int)response.StatusCode;
                await context.Response.WriteAsync(await response.Content.ReadAsStringAsync());
            }).RequireAuthorization();
        });
        await _serviceA.StartAsync();
        _clientA = _serviceA.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        _clientA.Dispose();
        await _serviceA.DisposeAsync();
        await _serviceB.DisposeAsync();
    }

    [Fact]
    public async Task ChainCarriesTheOriginalTokenAndBSeesTheSameIdentity()
    {
        var token = Token("user-42", "CatalogManager", "Customer");
        using var request = Call("/call/b", token);
        using var response = await _clientA.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("user-42", body.RootElement.GetProperty("sub").GetString());
        Assert.Equal(new[] { "CatalogManager", "Customer" }, body.RootElement.GetProperty("roles").EnumerateArray().Select(e => e.GetString()!).ToArray());
    }

    [Fact]
    public async Task ForgedIdentityHeaderBesideAValidTokenChangesNothing()
    {
        var token = Token("user-42", "Customer");
        using var request = Call("/call/b", token);
        request.Headers.Add("X-User-Id", "attacker");
        using var response = await _clientA.SendAsync(request);

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("user-42", body.RootElement.GetProperty("sub").GetString());
        Assert.Equal(string.Empty, body.RootElement.GetProperty("userIdHeader").GetString());
    }

    [Fact]
    public async Task NoIncomingTokenMeansNoOutgoingTokenAndTheProtectedRouteRefuses()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/call/b");
        using var response = await _clientA.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task DestinationOutsideTheAllowListGetsNoToken()
    {
        var token = Token("user-42", "Customer");
        using var request = Call("/call/outside", token);
        using var response = await _clientA.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task TokenValueIsNeverLogged()
    {
        var token = Token("user-42", "Customer");
        using var good = Call("/call/b", token);
        using var denied = Call("/call/outside", token);
        (await _clientA.SendAsync(good)).Dispose();
        (await _clientA.SendAsync(denied)).Dispose();

        Assert.DoesNotContain(_logs.Messages, message => message.Contains(token, StringComparison.Ordinal));
    }

    private WebApplication Build(Action<WebApplicationBuilder> configure, Action<WebApplication> map)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Security:Issuer"] = "https://issuer.test",
            ["Security:Audience"] = "eshop-api",
            ["Security:TestSigningKey"] = Key
        });
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(_logs);
        builder.Logging.SetMinimumLevel(LogLevel.Trace);
        builder.Services.AddEShopAuthentication(builder.Configuration, builder.Environment);
        configure(builder);
        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        map(app);
        return app;
    }

    private static HttpRequestMessage Call(string path, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    private static string Token(string sub, params string[] roles)
    {
        var claims = new[]
        {
            new Claim("sub", sub),
            new Claim("realm_access", JsonSerializer.Serialize(new { roles }))
        };
        var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)), SecurityAlgorithms.HmacSha256);
        var jwt = new JwtSecurityToken("https://issuer.test", "eshop-api", claims, expires: DateTime.UtcNow.AddMinutes(5), signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<string> _messages = new();
        public IReadOnlyCollection<string> Messages => _messages;
        public ILogger CreateLogger(string categoryName) => new CapturingLogger(_messages);
        public void Dispose() { }

        private sealed class CapturingLogger(System.Collections.Concurrent.ConcurrentQueue<string> messages) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                messages.Enqueue(formatter(state, exception) + exception);
        }
    }
}
