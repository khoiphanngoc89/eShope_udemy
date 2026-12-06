using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace BuildBlock.Security;

public static class SecurityServiceCollectionExtensions
{
    public static IServiceCollection AddEShopAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        if (!string.IsNullOrWhiteSpace(configuration[$"{SecurityOptions.SectionName}:TestSigningKey"]) && !environment.IsDevelopment())
        {
            throw new InvalidOperationException("Security:TestSigningKey is only supported in Development.");
        }

        services.AddOptions<SecurityOptions>()
            .Bind(configuration.GetSection(SecurityOptions.SectionName))
            .Validate<IHostEnvironment>((options, env) => string.IsNullOrWhiteSpace(options.TestSigningKey) || env.IsDevelopment(),
                "Security:TestSigningKey is only supported in Development.")
            .ValidateOnStart();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<SecurityOptions>>((jwt, securityOptions) =>
            {
                var options = securityOptions.Value;
                jwt.RequireHttpsMetadata = options.RequireHttpsMetadata;
                jwt.MapInboundClaims = false;
                if (!string.IsNullOrWhiteSpace(options.MetadataAddress))
                {
                    jwt.MetadataAddress = options.MetadataAddress;
                }
                jwt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = !string.IsNullOrWhiteSpace(options.Issuer),
                    ValidIssuer = options.Issuer,
                    ValidateAudience = !string.IsNullOrWhiteSpace(options.Audience),
                    ValidAudience = options.Audience,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true
                };

                if (!string.IsNullOrWhiteSpace(options.TestSigningKey))
                {
                    jwt.TokenValidationParameters.IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.TestSigningKey));
                }
            });

        services.AddTransient<Microsoft.AspNetCore.Authentication.IClaimsTransformation, KeycloakRolesClaimsTransformation>();
        services.AddAuthorization(options =>
        {
            options.AddPolicy(EShopPolicies.CatalogRead, policy => policy.RequireAssertion(_ => true));
            options.AddPolicy(EShopPolicies.CatalogWrite, policy => policy.RequireRole(EShopRoles.CatalogManager, EShopRoles.Administrator));
            options.AddPolicy(EShopPolicies.CatalogImport, policy => policy.RequireRole(EShopRoles.Administrator));
        });
        return services;
    }
}
