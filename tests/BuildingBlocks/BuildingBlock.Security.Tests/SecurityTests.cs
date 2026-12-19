using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BuildingBlock.Security.Tests;

public sealed class SecurityTests
{
    [Fact]
    public async Task RealmRolesBecomeRoleClaimsAndPoliciesEnforceTheMatrix()
    {
        var transformation = new KeycloakRolesClaimsTransformation();
        var principal = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim("realm_access", "{\"roles\":[\"Customer\",\"CatalogManager\"]}")], "test"));
        principal = await transformation.TransformAsync(principal);
        Assert.True(principal.IsInRole(EShopRoles.Customer));
        Assert.True(principal.IsInRole(EShopRoles.CatalogManager));

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddEShopAuthentication(new ConfigurationBuilder().Build(), new TestEnvironment());
        using var provider = services.BuildServiceProvider();
        var authorization = provider.GetRequiredService<IAuthorizationService>();
        Assert.False((await authorization.AuthorizeAsync(new ClaimsPrincipal(new ClaimsIdentity()), EShopPolicies.CatalogRead)).Succeeded);
        Assert.True((await authorization.AuthorizeAsync(principal, EShopPolicies.CatalogRead)).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(principal, EShopPolicies.CatalogImport)).Succeeded);
        principal.AddIdentity(new ClaimsIdentity([new Claim(ClaimTypes.Role, EShopRoles.Administrator)], "other"));
        Assert.True((await authorization.AuthorizeAsync(principal, EShopPolicies.CatalogWrite)).Succeeded);
        Assert.True((await authorization.AuthorizeAsync(principal, EShopPolicies.CatalogImport)).Succeeded);
        var customer = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, EShopRoles.Customer)], "test"));
        Assert.False((await authorization.AuthorizeAsync(customer, EShopPolicies.CatalogWrite)).Succeeded);
    }

    [Theory]
    [InlineData("https://wrong.test", "eshop-api")]
    [InlineData("https://issuer.test", "wrong")]
    public async Task WrongIssuerOrAudienceIsRejected(string issuer, string audience)
    {
        const string keyText = "security-test-signing-key-long-enough-for-hmac-sha256";
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IHostEnvironment>(new TestEnvironment());
        services.AddEShopAuthentication(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Security:Issuer"] = "https://issuer.test",
            ["Security:Audience"] = "eshop-api",
            ["Security:TestSigningKey"] = keyText
        }).Build(), new TestEnvironment());
        using var provider = services.BuildServiceProvider();
        var validation = provider.GetRequiredService<IOptionsMonitor<Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerOptions>>().Get("Bearer").TokenValidationParameters;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyText));
        var token = new JwtSecurityToken(issuer, audience, expires: DateTime.UtcNow.AddMinutes(5), signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        await Assert.ThrowsAnyAsync<SecurityTokenException>(() => Task.Run(() => new JwtSecurityTokenHandler().ValidateToken(new JwtSecurityTokenHandler().WriteToken(token), validation, out _)));
    }

    private sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
