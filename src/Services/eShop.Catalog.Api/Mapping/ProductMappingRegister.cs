using eShop.Catalog.Api.Products.CreateProduct;
using eShop.Catalog.Api.Products.GetProducts;
using eShop.Catalog.Api.Products.ImportProducts;
using eShop.Catalog.Api.Products.UpdateProduct;
using Mapster;

namespace eShop.Catalog.Api.Mapping;

public sealed class ProductMappingRegister : IRegister
{
    public void Register(TypeAdapterConfig config)
    {
        ConfigureNewProduct<CreateProductCommand>(config);
        ConfigureNewProduct<ImportedProduct>(config);

        config.NewConfig<UpdateProductCommand, Product>()
            .Ignore(dest => dest.Id)
            .Ignore(dest => dest.IsActive)
            .Ignore(dest => dest.IsDeleted)
            .Ignore(dest => dest.CreatedAt)
            .Ignore(dest => dest.LastModified)
            .Ignore(dest => dest.CreatedBy!)
            .Ignore(dest => dest.LastModifiedBy!);

        config.NewConfig<CreateProductRequest, CreateProductCommand>();
        config.NewConfig<UpdateProductRequest, UpdateProductCommand>();
        config.NewConfig<GetProductsRequest, GetProductsQuery>();
    }

    private static void ConfigureNewProduct<TSource>(TypeAdapterConfig config)
    {
        config.NewConfig<TSource, Product>()
            .Map(dest => dest.Id, _ => Guid.NewGuid())
            .Map(dest => dest.IsActive, _ => true)
            .Map(dest => dest.IsDeleted, _ => false)
            .Ignore(dest => dest.CreatedAt)
            .Ignore(dest => dest.LastModified)
            .Ignore(dest => dest.CreatedBy!)
            .Ignore(dest => dest.LastModifiedBy!);
    }
}
