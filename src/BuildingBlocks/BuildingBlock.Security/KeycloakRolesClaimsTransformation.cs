using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;

namespace BuildingBlock.Security;

public sealed class KeycloakRolesClaimsTransformation : IClaimsTransformation
{
    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        var identity = principal.Identities.FirstOrDefault(i => i.IsAuthenticated);
        if (identity is null)
        {
            return Task.FromResult(principal);
        }

        foreach (var claim in identity.FindAll("realm_access").ToArray())
        {
            AddRealmRoles(identity, claim.Value);
        }

        return Task.FromResult(principal);
    }

    private static void AddRealmRoles(ClaimsIdentity identity, string realmAccessJson)
    {
        try
        {
            using var document = JsonDocument.Parse(realmAccessJson);
            if (!document.RootElement.TryGetProperty("roles", out var roles) || roles.ValueKind != JsonValueKind.Array)
            {
                return;
            }

            foreach (var role in roles.EnumerateArray().Where(r => r.ValueKind == JsonValueKind.String))
            {
                var name = role.GetString()!;
                if (!identity.HasClaim(ClaimTypes.Role, name))
                {
                    identity.AddClaim(new Claim(ClaimTypes.Role, name));
                }
            }
        }
        catch (JsonException)
        {
            return;
        }
    }
}
