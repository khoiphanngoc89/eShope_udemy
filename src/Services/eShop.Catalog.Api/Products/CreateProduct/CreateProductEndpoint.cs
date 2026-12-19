using eShop.Catalog.Api.OpenApi;
namespace eShop.Catalog.Api.Products.CreateProduct;
using BuildingBlock.Security;

public sealed record CreateProductRequest(
    string Name,
    int Amount,
    decimal CostPrice,
    decimal SewingCost,
    decimal FabricCostAccessoriesCost,
    decimal PackagingCost,
    string Description,
    string ImageFile,
    List<string> Categories);

public sealed record CreateProductResponse(Guid Id);

public sealed class CreateProductEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("/products", async (CreateProductRequest request, IMapper mapper, ISender sender, CancellationToken cancellationToken) =>
        {
            var command = mapper.Map<CreateProductCommand>(request);
            var result = await sender.Send(command, cancellationToken);
            return Results.Created($"/products/{result.Id}", new CreateProductResponse(result.Id));
        })
        .WithName("CreateProduct")
        .RequireAuthorization(EShopPolicies.CatalogWrite)
        .WithSummary("Create a product")
        .WithDescription("Creates a product and returns the created product result.")
        .WithTags("Products")
        .WithVersion("1.0")
        .ProducesAuthErrors(roleRestricted: true)
        .Produces<CreateProductResponse>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status400BadRequest);
    }
}
