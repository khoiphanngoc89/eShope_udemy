namespace eShop.Catalog.Api.OpenApi;

internal static class AuthResponsesExtensions
{
    internal static RouteHandlerBuilder ProducesAuthErrors(this RouteHandlerBuilder builder, bool roleRestricted)
    {
        builder.Produces(StatusCodes.Status401Unauthorized);
        return roleRestricted ? builder.Produces(StatusCodes.Status403Forbidden) : builder;
    }
}
