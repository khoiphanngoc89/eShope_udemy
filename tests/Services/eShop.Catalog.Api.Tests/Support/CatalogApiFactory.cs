using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace eShop.Catalog.Api.Tests.Support;

public sealed class CatalogApiFactory : WebApplicationFactory<Program>
{
    public const string TestSigningKey = "catalog-test-signing-key-that-is-long-enough-for-hmac-sha256";
    public InMemoryDocumentSession Documents { get; } = new();
    public InMemorySearchStore<Product> Search { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:CatalogDb"] = "Host=127.0.0.1;Database=catalog_tests;Username=x;Password=x",
                ["Security:Issuer"] = "http://localhost:8088/auth/realms/eshop",
                ["Security:Audience"] = "eshop-api",
                ["Security:TestSigningKey"] = TestSigningKey,
                ["Security:RequireHttpsMetadata"] = "false"
            });
        });
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDocumentSession>();
            services.RemoveAll<ISearchStore<Product>>();
            services.AddSingleton(Documents);
            services.AddSingleton<IDocumentSession>(_ => Documents.CreateSession());
            services.AddSingleton<ISearchStore<Product>>(Search);
        });
    }

    protected override void ConfigureClient(HttpClient client) =>
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", CreateToken("Administrator"));

    public static string CreateToken(params string[] roles)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSigningKey));
        var roleJson = System.Text.Json.JsonSerializer.Serialize(new { roles });
        var token = new JwtSecurityToken("http://localhost:8088/auth/realms/eshop", "eshop-api", [new Claim("sub", "catalog-test"), new Claim("realm_access", roleJson)],
            notBefore: DateTime.UtcNow.AddMinutes(-1), expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
