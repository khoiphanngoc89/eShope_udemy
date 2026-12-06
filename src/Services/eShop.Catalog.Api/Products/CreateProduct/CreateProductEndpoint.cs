namespace eShop.Catalog.Api.Products.CreateProduct;
using BuildBlock.Security;

public sealed record CreateProductRequest(
    string Name,
    int Amount,
    decimal CostPrice,
    decimal SewingCost,
    decimal FabricCostAccessoriesCost,
    decimal PackagingCost,
    string Description,
    string ImageFile,
    List<string> Categories) : ICommand<CreateProductResult>;
public sealed record CreateProductResponse(Guid Id);
public sealed class CreateProductEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("/products", async (CreateProductCommand command, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(command, cancellationToken);
            return Results.Created($"/products/{result.Id}", result);
        })
        .WithName("CreateProduct")
        .RequireAuthorization(EShopPolicies.CatalogWrite)
        .WithSummary("Create a product")
        .WithDescription("Creates a product and returns the created product result.")
        .WithTags("Products")
        .Produces<CreateProductResult>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status400BadRequest);
    }


}
